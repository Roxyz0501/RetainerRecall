using Dalamud.Game.ClientState.Conditions;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Component.GUI;
using Lumina.Excel.Sheets;

namespace RetainerRecall;

internal sealed unsafe class ListingGamePort(IGameGui gui, IPlayerState player, ICondition condition, IDataManager data) : IPatrolListingPort, IListingReader
{
    public bool FromRetainer;
    public uint OwnerAddonId;
    private nint ownerAddress;
    private nint menuAddress;
    private Stock? ownedStock;
    private ulong patrolCharacter, patrolRetainer;
    private nint patrolWindow;
    private bool restoring;
    public bool Patrol => patrolWindow != 0;
    public Func<bool>? Comparing;
    public bool Interference
    {
        get
        {
            var framework = FFXIVClientStructs.FFXIV.Client.System.Framework.Framework.Instance();
            return framework == null || (!Patrol && framework->WindowInactive) ||
                Visible("SelectYesno") || Visible("InputNumeric") || Visible("SelectString") ||
                (Visible("ItemSearchResult") && Comparing?.Invoke() != true) || Visible("ItemHistory");
        }
    }
    public bool Visible(string name) { var addon = gui.GetAddonByName<AtkUnitBase>(name); return addon != null && addon->IsVisible; }
    private static bool Loaded(InventoryContainer* bag) => bag != null && bag->IsLoaded && bag->Items != null && bag->Size is > 0 and <= 200;
    public static bool AllowedInventory(InventoryType inventory) => InventoryScopes.PlayerItems.Contains(inventory) || InventoryScopes.RetainerBags.Contains(inventory);

    private static bool SaleableSlot(InventoryItem* value) =>
        value->Flags is 0 or InventoryItem.ItemFlags.HighQuality && value->SpiritbondOrCollectability == 0;

    public bool HasPatrolStock(IReadOnlyCollection<uint> ids)
    {
        if (ids.Count == 0 || !player.IsLoaded) return false;
        var manager = InventoryManager.Instance();
        if (manager == null) return false;
        foreach (var type in InventoryScopes.PlayerBags)
        {
            var bag = manager->GetInventoryContainer(type);
            if (!Loaded(bag)) continue;
            for (var i = 0; i < bag->Size; i++)
            {
                var slot = bag->GetInventorySlot(i);
                if (slot != null && !slot->IsSymbolic && slot->Quantity > 0 && SaleableSlot(slot) && ids.Contains(slot->ItemId)) return true;
            }
        }
        return false;
    }

    public bool PreparePatrol()
    {
        var window = gui.GetAddonByName<AtkUnitBase>("RetainerSellList");
        var manager = RetainerManager.Instance();
        if (!player.IsLoaded || player.ContentId == 0 || manager == null || !manager->IsReady ||
            manager->LastSelectedRetainerId == 0 || window == null || !window->IsReady || !window->IsVisible ||
            Visible("ContextMenu") || Visible("RetainerSell") || Visible("ItemSearchResult")) return false;
        foreach (var name in PlayerBagWindows)
        {
            var owner = gui.GetAddonByName<AtkUnitBase>(name);
            if (owner == null || !owner->IsVisible || !owner->IsReady) continue;
            FromRetainer = false;
            OwnerAddonId = owner->Id; ownerAddress = (nint)owner;
            patrolWindow = (nint)window; patrolRetainer = manager->LastSelectedRetainerId; patrolCharacter = player.ContentId;
            return true;
        }
        return false;
    }
    private static readonly string[] PlayerBagWindows = ["Inventory", "InventoryLarge", "InventoryExpansion"];

    private bool OwnedEditorPresent()
    {
        if (!Patrol || ownedStock is not { } source) return false;
        var sale = gui.GetAddonByName<AddonRetainerSell>("RetainerSell");
        var agent = RetainerAgentState.Instance();
        return sale != null && sale->IsReady && (sale->IsVisible || restoring) && agent != null &&
            agent->RetainerSellAddonId == sale->Id && (int)agent->SellItemInventoryType == source.Inventory &&
            agent->SellItemInventorySlot == source.Slot;
    }

    public ListingFrame? Read() => Read(FromRetainer);
    public ListingFrame? Read(bool fromRetainer)
    {
        var window = gui.GetAddonByName<AtkUnitBase>("RetainerSellList");
        if (!player.IsLoaded || player.ContentId == 0 || !condition[ConditionFlag.OccupiedSummoningBell] || window == null || !window->IsReady ||
            (!window->IsVisible && !(Patrol && (nint)window == patrolWindow && (Comparing?.Invoke() == true || OwnedEditorPresent())))) return null;
        var manager = InventoryManager.Instance(); var retainers = RetainerManager.Instance();
        if (manager == null || retainers == null || !retainers->IsReady || retainers->LastSelectedRetainerId == 0) return null;
        if (Patrol)
        {
            var active = retainers->GetActiveRetainer();
            if (active == null || active->RetainerId != patrolRetainer || retainers->LastSelectedRetainerId != patrolRetainer ||
                player.ContentId != patrolCharacter || (nint)window != patrolWindow) return null;
        }
        var market = manager->GetInventoryContainer(InventoryType.RetainerMarket);
        if (!Loaded(market) || market->Size != 20) return null;
        List<Offer> offers = [];
        for (var i = 0; i < market->Size; i++)
        {
            var value = market->GetInventorySlot(i);
            if (value == null || value->IsSymbolic) return null;
            if (value->ItemId == 0) continue;
            if (value->Quantity <= 0 || value->Slot != i) return null;
            offers.Add(new(i, value->ItemId, (byte)value->Flags, value->Quantity, checked((long)manager->GetRetainerMarketPrice((short)i))));
        }
        List<Stock> stocks = [];
        Lumina.Excel.ExcelSheet<Item>? items = null;
        foreach (var type in fromRetainer ? InventoryScopes.RetainerBags : Patrol ? InventoryScopes.PlayerBags : InventoryScopes.PlayerItems)
        {
            var bag = manager->GetInventoryContainer(type);
            if (!Loaded(bag)) return null;
            for (var i = 0; i < bag->Size; i++)
            {
                var value = bag->GetInventorySlot(i);
                if (value == null || value->IsSymbolic) return null;
                if (value->ItemId == 0 || value->Quantity == 0) continue;
                if (Patrol && !SaleableSlot(value)) continue;
                var row = (items ??= data.GetExcelSheet<Item>()).GetRowOrDefault(value->ItemId);
                if (value->Quantity < 0 || value->Slot != i || row == null) return null;
                if (Patrol && (row.Value.IsUntradable || row.Value.ItemSearchCategory.RowId == 0)) continue;
                stocks.Add(new((int)type, i, value->ItemId, (byte)value->Flags, value->Quantity, checked((int)row.Value.StackSize)));
            }
        }
        return new(player.ContentId, retainers->LastSelectedRetainerId, (nint)window, stocks.ToArray(), offers.ToArray(), market->Size);
    }

    public Stock? ContextSource(InventoryType inventory, int slot, uint ownerId, out ListingFrame? frame)
    {
        frame = null;
        var agent = AgentInventoryContext.Instance();
        if (agent == null || !AllowedInventory(inventory) || agent->TargetInventoryId != inventory || agent->TargetInventorySlotId != slot || agent->OwnerAddonId != ownerId) return null;
        FromRetainer = InventoryScopes.RetainerBags.Contains(agent->TargetInventoryId);
        frame = Read();
        if (frame == null) return null;
        var source = frame.Stock.SingleOrDefault(x => x.Inventory == (int)agent->TargetInventoryId && x.Slot == agent->TargetInventorySlotId);
        if (source == null || agent->TargetInventorySlot == null || agent->TargetInventorySlot->ItemId != source.ItemId) return null;
        OwnerAddonId = agent->OwnerAddonId;
        var owner = Owner();
        if (owner == null || !owner->IsVisible || !owner->IsReady) return null;
        ownerAddress = (nint)owner;
        return source;
    }
    private AtkUnitBase* Owner()
    {
        var stage = AtkStage.Instance();
        return stage == null || stage->RaptureAtkUnitManager == null || OwnerAddonId > ushort.MaxValue ? null : stage->RaptureAtkUnitManager->GetAddonById((ushort)OwnerAddonId);
    }
    private void ValidateSource(Stock source)
    {
        if (Read()?.Stock.Contains(source) != true) throw new LocalizedException(L.M("SourceChanged"));
        var owner = Owner();
        if (owner == null || !owner->IsReady || (nint)owner != ownerAddress ||
            (!owner->IsVisible && Comparing?.Invoke() != true && !OwnedEditorPresent())) throw new LocalizedException(L.M("OwnerClosed"));
    }
    private static bool TargetMatches(Stock source)
    {
        var agent = AgentInventoryContext.Instance();
        return agent != null && (int)agent->TargetInventoryId == source.Inventory && agent->TargetInventorySlotId == source.Slot &&
            agent->TargetInventorySlot != null && agent->TargetInventorySlot->ItemId == source.ItemId && (byte)agent->TargetInventorySlot->Flags == source.Flags;
    }
    public void DismissInitialMenu()
    {
        var menu = gui.GetAddonByName<AtkUnitBase>("ContextMenu");
        if (menu != null && menu->IsVisible) menu->Close(true);
    }
    public void OpenMenu(Stock source)
    {
        ValidateSource(source);
        if (Visible("ContextMenu") || Visible("RetainerSell")) throw new LocalizedException(L.M("OtherMenu"));
        var agent = AgentInventoryContext.Instance();
        if (agent == null) throw new LocalizedException(L.M("ContextUnavailable"));
        if (Patrol) ownedStock = source;
        agent->OpenForItemSlot((InventoryType)source.Inventory, source.Slot, 0, OwnerAddonId);
        menuAddress = (nint)gui.GetAddonByName<AtkUnitBase>("ContextMenu");
    }
    public bool SelectSale(Stock source)
    {
        ValidateSource(source);
        var menu = gui.GetAddonByName<AtkUnitBase>("ContextMenu");
        if (menu == null || !menu->IsVisible || !menu->IsReady) return false;
        if ((nint)menu != menuAddress || !TargetMatches(source) ||
            (Patrol && (menu->BlockedParentId != OwnerAddonId || AgentInventoryContext.Instance()->OwnerAddonId != OwnerAddonId)))
            throw new LocalizedException(L.M("WrongItemMenu"));
        var label = data.GetExcelSheet<Addon>().GetRow(99).Text.ToString();
        NativeMenu.Select(menu, label);
        return true;
    }
    public SaleDialog? Dialog(Stock source)
    {
        ValidateSource(source);
        var addon = gui.GetAddonByName<AddonRetainerSell>("RetainerSell");
        if (addon == null || !addon->IsReady || (!addon->IsVisible && Comparing?.Invoke() != true && !restoring)) return null;
        var agent = RetainerAgentState.Instance();
        if (agent == null || (int)agent->SellItemInventoryType != source.Inventory || agent->SellItemInventorySlot != source.Slot || agent->RetainerSellAddonId != addon->Id || addon->Quantity == null || addon->AskingPrice == null || addon->Confirm == null) throw new LocalizedException(L.M("SaleDialogMismatch"));
        return new((nint)addon, addon->Quantity->Value, addon->AskingPrice->Value, addon->Quantity->Data.Max, addon->AskingPrice->Data.Max);
    }
    public void Fill(Stock source, SaleDialog dialog, int quantity, int price)
    {
        var current = Dialog(source);
        if (current == null || current.Address != dialog.Address || quantity <= 0 || quantity > current.MaxQuantity || price <= 0 || price > current.MaxPrice) throw new LocalizedException(L.M("InputRange"));
        var addon = (AddonRetainerSell*)current.Address;
        // Normal numeric-input UI callbacks; no inventory mutation or MoveToRetainerMarket call.
        NativeMenu.Callback((AtkUnitBase*)addon, 3, quantity);
        NativeMenu.Callback((AtkUnitBase*)addon, 2, price);
    }
    public void Confirm(Stock source, SaleDialog dialog, int quantity, int price)
    {
        var current = Dialog(source);
        if (current == null || current.Address != dialog.Address || current.Price != price || current.Quantity != quantity) throw new LocalizedException(L.M("ConfirmMismatch"));
        var addon = (AddonRetainerSell*)current.Address;
        if (Patrol)
        {
            var manager = RetainerManager.Instance();
            var active = manager == null ? null : manager->GetActiveRetainer();
            if (active == null || active->RetainerId != patrolRetainer || active->MarketItemCount >= 20)
                throw new LocalizedException(L.M("ListingSessionChanged"));
        }
        if (addon->Confirm->OwnerNode == null || !addon->Confirm->IsEnabled || addon->AtkValues == null || addon->AtkValuesCount < 9 || addon->AtkValues[5].Int != price || addon->AtkValues[8].Int != quantity) throw new LocalizedException(L.M("ButtonValues"));
        var agent = RetainerAgentState.Instance();
        if (agent == null || agent->SellItemUnitPrice != price || agent->SellItemQuantity != quantity) throw new LocalizedException(L.M("AgentValues"));
        NativeButton.Click((AtkUnitBase*)addon, addon->Confirm);
    }

    public void CloseSale(Stock source, SaleDialog dialog)
    {
        var current = Dialog(source);
        if (current == null || current.Address != dialog.Address) throw new LocalizedException(L.M("SaleDialogMismatch"));
        ((AtkUnitBase*)current.Address)->Close(true);
    }

    public bool CanEditSale(SaleDialog dialog)
    {
        var addon = gui.GetAddonByName<AtkUnitBase>("RetainerSell");
        return (nint)addon == dialog.Address && addon != null && addon->IsVisible && addon->IsReady &&
            !Visible("ItemSearchResult") && !Visible("ItemHistory");
    }

    public void EndPatrol()
    {
        if (!Patrol || restoring) return;
        restoring = true;
        try
        {
            if (ownedStock is not { } source) return;
            var frame = Read(false);
            if (frame == null || frame.Window != patrolWindow || frame.Character != patrolCharacter || frame.Retainer != patrolRetainer ||
                !frame.Stock.Contains(source)) return;
            if (OwnedEditorPresent())
            {
                if (Dialog(source) is { } dialog) CloseSale(source, dialog);
            }
            else if ((nint)gui.GetAddonByName<AtkUnitBase>("ContextMenu") == menuAddress && TargetMatches(source))
                DismissInitialMenu();
        }
        finally { restoring = false; ownedStock = null; menuAddress = patrolWindow = ownerAddress = 0; OwnerAddonId = 0; }
    }
}
