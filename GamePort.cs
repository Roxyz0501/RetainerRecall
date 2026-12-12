using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Component.GUI;
using Lumina.Excel.Sheets;

namespace RetainerRecall;

internal sealed unsafe class GamePort(IGameGui gui, IPlayerState player, IDataManager data) : IRecallPort
{
    private nint ownedMenu;
    private int ownedRow = -1;
    public AtkUnitBase* Window => gui.GetAddonByName<AtkUnitBase>("RetainerSellList");
    private static readonly string[] ConflictingWindows = ["ContextMenu", "InventoryContext", "SelectYesno", "InputNumeric", "RetainerSell", "SelectString"];
    public bool IsBusy
    {
        get
        {
            foreach (var name in ConflictingWindows)
            {
                var addon = gui.GetAddonByName<AtkUnitBase>(name);
                if (addon != null && addon->IsVisible && !(name == "ContextMenu" && (nint)addon == ownedMenu)) return true;
            }
            return false;
        }
    }

    public Snapshot? Read()
    {
        var window = Window;
        var manager = InventoryManager.Instance();
        var retainer = RetainerManager.Instance();
        if (!player.IsLoaded || player.ContentId == 0 || window == null || !window->IsVisible || manager == null || retainer == null || !retainer->IsReady || retainer->LastSelectedRetainerId == 0) return null;
        var container = manager->GetInventoryContainer(InventoryType.RetainerMarket);
        if (!Valid(container) || container->Size > 20) return null;
        List<Listing> listings = [];
        for (var i = 0; i < container->Size; i++)
        {
            var item = container->GetInventorySlot(i);
            if (item == null || item->IsSymbolic) return null;
            if (item->ItemId == 0) continue;
            if (item->Quantity <= 0 || item->Slot != i || item->Container != InventoryType.RetainerMarket) return null;
            listings.Add(new(i, item->ItemId, item->Quantity, (byte)item->Flags));
        }
        return new(retainer->LastSelectedRetainerId, player.ContentId, (nint)window, listings.ToArray());
    }

    private static bool Valid(InventoryContainer* container) => container != null && container->IsLoaded && container->Items != null && container->Size > 0 && container->Size <= 200;
    private static InventoryType[] Bags(Destination target) => target == Destination.Player ? InventoryScopes.PlayerBags : InventoryScopes.RetainerBags;

    public bool HasSpace(Destination target)
    {
        var manager = InventoryManager.Instance();
        if (manager == null) return false;
        var free = false;
        foreach (var bag in Bags(target))
        {
            var container = manager->GetInventoryContainer(bag);
            if (!Valid(container)) return false;
            for (var i = 0; i < container->Size; i++)
            {
                var item = container->GetInventorySlot(i);
                if (item == null) return false;
                if (item->ItemId == 0) free = true;
            }
        }
        return free;
    }

    public long Count(Destination target, Listing listing) => InspectDestination(target, listing).Count;

    public (bool Space, long Count) InspectDestination(Destination target, Listing listing)
    {
        var manager = InventoryManager.Instance();
        if (manager == null) return (false, -1);
        long count = 0;
        var free = false;
        // The normal menu may return equipment to the Armoury Chest according to game settings.
        // Count both possible destinations, including when a full chest falls back to player bags.
        var destinations = target == Destination.Player ? InventoryScopes.PlayerItems : InventoryScopes.RetainerBags;
        var crystals = target == Destination.Player ? InventoryType.Crystals : InventoryType.RetainerCrystals;
        for (var page = 0; page <= destinations.Length; page++)
        {
            var bag = page == destinations.Length ? crystals : destinations[page];
            var ordinaryBag = Bags(target).AsSpan().Contains(bag);
            var container = manager->GetInventoryContainer(bag);
            if (!Valid(container)) return (free && !ordinaryBag, -1);
            for (var i = 0; i < container->Size; i++)
            {
                var item = container->GetInventorySlot(i);
                if (item == null || item->IsSymbolic) return (free && !ordinaryBag, -1);
                if (ordinaryBag && item->ItemId == 0) free = true;
                if (item->ItemId == listing.ItemId && (byte)item->Flags == listing.Flags) count += item->Quantity;
            }
        }
        return (free, count);
    }

    private void Validate(Listing listing)
    {
        var snapshot = Read();
        if (snapshot == null || !snapshot.Listings.Contains(listing) || IsBusy)
            throw new LocalizedException(L.M("RecallValidate"));
    }
    public void OpenRecallMenu(Listing listing)
    {
        Validate(listing);
        var agent = RetainerAgentState.Instance();
        if (agent == null || agent->SellListEntryCount is < 1 or > 20 || agent->RetainerSellListAddonId != Window->Id) throw new LocalizedException(L.M("SellListMismatch"));
        ownedRow = -1;
        for (var row = 0; row < agent->SellListEntryCount; row++)
        {
            var entry = agent->SellListEntries[row];
            var itemId = entry.ItemId >= 1000000 ? entry.ItemId - 1000000 : entry.ItemId;
            if (entry.InventorySlot == listing.Slot && itemId == listing.ItemId && entry.Quantity == listing.Quantity) { ownedRow = row; break; }
        }
        if (ownedRow < 0) throw new LocalizedException(L.M("RowMissing"));
        // Normal sell-list row context-menu callback; row order is not inventory slot order.
        NativeMenu.Callback(Window, 0, ownedRow, 1);
        ownedMenu = (nint)gui.GetAddonByName<AtkUnitBase>("ContextMenu");
    }
    public bool SelectRecall(Destination target, Listing listing)
    {
        Validate(listing);
        var menu = gui.GetAddonByName<AtkUnitBase>("ContextMenu");
        if (menu == null || !menu->IsVisible || !menu->IsReady) return false;
        var agent = RetainerAgentState.Instance();
        if ((nint)menu != ownedMenu || agent == null || agent->ContextMenuIndex != ownedRow || ownedRow < 0 || ownedRow >= agent->SellListEntryCount || agent->SellListEntries[ownedRow].InventorySlot != listing.Slot)
            throw new LocalizedException(L.M("RecallTargetChanged"));
        var context = AgentContext.Instance();
        if (context == null || context->OwnerAddon != Window->Id) throw new LocalizedException(L.M("RecallOwnerChanged"));
        if (!HasSpace(target)) throw new LocalizedException(L.M("NoSpace"));
        var label = data.GetExcelSheet<Addon>().GetRow(target == Destination.Player ? 976u : 958u).Text.ToString();
        NativeMenu.Select(menu, label);
        return true;
    }
    public void ResetMenu() { ownedMenu = 0; ownedRow = -1; }
}
