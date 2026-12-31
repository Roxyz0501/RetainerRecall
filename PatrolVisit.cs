using Dalamud.Game.ClientState.Conditions;
using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Component.GUI;
using Addon = Lumina.Excel.Sheets.Addon;
using Lumina.Text.ReadOnly;

namespace RetainerRecall;

internal readonly record struct VisitRetainer(ulong Character, ulong Id, int MarketCount);

internal interface IVisitDesk
{
    VisitRetainer? ReadRetainer(string? name = null);
    bool MenuVisible { get; }
    bool TryOpenMarket();
    nint SaleList { get; }
    bool OwnListPresent(nint expected);
    bool SaleListLoaded(int expectedOffers);
    bool TryCloseMarket(nint list);
    bool AtRetainerMenu { get; }
}

internal sealed class PatrolVisit : IDisposable
{
    private enum Phase { Idle, Requested, Parked, Menu, Opening, Listing, Restoring }

    private readonly ICallGateSubscriber<string, object> additional, request;
    private readonly ICallGateSubscriber<string, string, object> ready;
    private readonly ICallGateSubscriber<object> finish;
    private readonly string requester;
    private readonly IVisitDesk desk;
    private readonly IPluginLog log;
    private readonly Func<bool> enabled, eligible, begin, running;
    private readonly Action cancel;
    private readonly Func<long> clock;
    private Phase phase;
    private ulong character, retainerId;
    private string retainerName = "";
    private nint ownedList;
    private long deadline, nextCheck;
    private bool opened, closing, disposed;

    public bool Active => phase is not (Phase.Idle or Phase.Parked);
    private bool OwnsLease => phase is Phase.Menu or Phase.Opening or Phase.Listing or Phase.Restoring;

    public PatrolVisit(IDalamudPluginInterface pi, IGameGui gui, IPlayerState player, ICondition condition,
        IDataManager data, IPluginLog log, Func<bool> eligible, Func<bool> begin, Func<bool> running, Action cancel,
        Func<bool>? enabled = null)
        : this(pi, new VisitDesk(gui, player, condition, data), log, eligible, begin, running, cancel,
            enabled ?? (() => true), () => Environment.TickCount64) { }

    internal PatrolVisit(IDalamudPluginInterface pi, IVisitDesk desk, IPluginLog log, Func<bool> eligible,
        Func<bool> begin, Func<bool> running, Action cancel, Func<bool> enabled, Func<long> clock)
    {
        this.desk = desk;
        this.log = log;
        this.eligible = eligible;
        this.begin = begin;
        this.running = running;
        this.cancel = cancel;
        this.enabled = enabled;
        this.clock = clock;
        requester = pi.InternalName;
        additional = pi.GetIpcSubscriber<string, object>("AutoRetainer.OnRetainerAdditionalTask");
        request = pi.GetIpcSubscriber<string, object>("AutoRetainer.RequestPostprocess");
        ready = pi.GetIpcSubscriber<string, string, object>("AutoRetainer.OnRetainerReadyForPostprocess");
        finish = pi.GetIpcSubscriber<object>("AutoRetainer.FinishPostprocessRequest");
        additional.Subscribe(OnAdditional);
        try { ready.Subscribe(OnReady); }
        catch { additional.Unsubscribe(OnAdditional); throw; }
    }

    private void OnAdditional(string name)
    {
        // AutoRetainer clears its request queue before announcing a new visit.
        if (OwnsLease) Abandon();
        else Reset();
        try
        {
            if (disposed || !enabled() || !request.HasAction || !finish.HasAction) return;
            if (desk.ReadRetainer(name) is not { MarketCount: < 20 } active || !eligible()) return;
            character = active.Character;
            retainerId = active.Id;
            retainerName = name;
            Advance(Phase.Requested, 120_000);
            request.InvokeAction(requester);
        }
        catch (Exception error)
        {
            Reset();
            log.Warning(error, "Could not request AutoRetainer postprocessing");
        }
    }

    private void OnReady(string owner, string name)
    {
        if (owner != requester)
        {
            // A new grant supersedes an abandoned visit, but another extension
            // may legitimately run before our pending request receives its turn.
            if (OwnsLease) Abandon();
            return;
        }
        var expected = (phase is Phase.Requested or Phase.Parked) && retainerName == name;
        if (OwnsLease) Abandon();
        Advance(Phase.Menu, 10_000);
        try
        {
            if (!expected || disposed || !enabled()) Release();
        }
        catch (Exception error)
        {
            log.Warning(error, "Could not validate AutoRetainer postprocessing grant");
            Release();
        }
    }

    private void Advance(Phase next, int timeoutMs)
    {
        phase = next;
        nextCheck = 0;
        deadline = clock() + timeoutMs;
    }

    private bool SameVisit(VisitRetainer current) => current.Id == retainerId && current.Character == character;

    public void Tick()
    {
        if (!Active) return;
        var now = clock();
        if (phase == Phase.Requested)
        {
            // A named task can omit our grant. Release manual UI after the wait
            // while preserving this request for a slow preceding extension.
            if (now >= deadline) phase = Phase.Parked;
            return;
        }
        if (now < nextCheck) return;
        nextCheck = now + 100;
        try
        {
            if (desk.ReadRetainer() is not { } active || !SameVisit(active) || !finish.HasAction)
            {
                if (phase == Phase.Listing) CancelBatch();
                Release();
                return;
            }
            if (now >= deadline)
            {
                if (phase == Phase.Restoring)
                {
                    log.Warning("Timed out restoring the retainer menu after automatic listing");
                    Release();
                }
                else Stop();
                return;
            }
            switch (phase)
            {
                case Phase.Menu:
                    if (!desk.MenuVisible) return;
                    if (active.MarketCount >= 20 || desk.SaleList != 0 || !eligible())
                    {
                        Release();
                        return;
                    }
                    opened = true;
                    Advance(Phase.Opening, 10_000);
                    if (!desk.TryOpenMarket()) Release();
                    break;
                case Phase.Opening:
                    var list = desk.SaleList;
                    if (list == 0) return;
                    if (ownedList != 0 && list != ownedList) { Stop(); return; }
                    ownedList = list;
                    if (active.MarketCount >= 20) { Stop(); return; }
                    if (!desk.SaleListLoaded(active.MarketCount)) return;
                    if (!eligible()) { Stop(); return; }
                    Advance(Phase.Listing, 20 * 1000 * 60);
                    if (!begin()) Stop();
                    break;
                case Phase.Listing:
                    if (!desk.OwnListPresent(ownedList) || !running()) Stop();
                    break;
                case Phase.Restoring:
                    Restore();
                    break;
            }
        }
        catch (Exception error)
        {
            log.Warning(error, "AutoRetainer listing visit interrupted");
            if (phase == Phase.Restoring) Release();
            else Stop();
        }
    }

    private void Restore()
    {
        var list = desk.SaleList;
        if (list != 0)
        {
            if (ownedList == 0) ownedList = list; // Stop called while opening.
            if (list == ownedList && !closing) closing = desk.TryCloseMarket(list);
        }
        else if (ownedList != 0 && desk.AtRetainerMenu)
        {
            Release();
        }
    }

    public void Stop()
    {
        if (!OwnsLease) { Reset(); return; }
        if (phase == Phase.Restoring) return;
        if (phase == Phase.Listing) CancelBatch();
        if (!opened) { Release(); return; }
        Advance(Phase.Restoring, 10_000);
    }

    private void CancelBatch()
    {
        try { cancel(); }
        catch (Exception error) { log.Warning(error, "Could not stop automatic listing"); }
    }

    private void Abandon()
    {
        if (phase == Phase.Listing) CancelBatch();
        Reset();
    }

    private void Reset()
    {
        phase = Phase.Idle;
        character = retainerId = 0;
        retainerName = "";
        ownedList = 0;
        opened = closing = false;
    }

    private void Release()
    {
        var held = OwnsLease;
        Reset();
        if (!held) return;
        try { if (finish.HasAction) finish.InvokeAction(); }
        catch (Exception error) { log.Warning(error, "Could not release AutoRetainer postprocessing"); }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        try
        {
            Stop();
            if (phase == Phase.Restoring && desk.ReadRetainer() is { } current && SameVisit(current)) Restore();
        }
        finally
        {
            Release();
            additional.Unsubscribe(OnAdditional);
            ready.Unsubscribe(OnReady);
        }
    }
}

internal sealed unsafe class VisitDesk(IGameGui gui, IPlayerState player, ICondition condition, IDataManager data) : IVisitDesk
{
    private string? marketEntry;
    public VisitRetainer? ReadRetainer(string? name = null)
    {
        if (!player.IsLoaded || player.ContentId == 0 || !condition[ConditionFlag.OccupiedSummoningBell])
            return null;
        var manager = RetainerManager.Instance();
        if (manager == null || !manager->IsReady || manager->LastSelectedRetainerId == 0) return null;
        var active = manager->GetActiveRetainer();
        if (active == null || active->RetainerId != manager->LastSelectedRetainerId ||
            (name != null && active->NameString != name)) return null;
        return new(player.ContentId, active->RetainerId, active->MarketItemCount);
    }

    private AtkUnitBase* Window(string name)
    {
        var window = gui.GetAddonByName<AtkUnitBase>(name);
        return window != null && window->IsVisible && window->IsReady ? window : null;
    }

    public bool MenuVisible => Window("SelectString") != null;
    public bool AtRetainerMenu => MarketOption(Window("SelectString"), false) >= 0;
    public nint SaleList => (nint)Window("RetainerSellList");
    public bool OwnListPresent(nint expected)
    {
        var list = gui.GetAddonByName<AtkUnitBase>("RetainerSellList");
        return list != null && expected == (nint)list && list->IsReady &&
            (list->IsVisible || Window("RetainerSell") != null || Window("ItemSearchResult") != null);
    }
    public bool SaleListLoaded(int expectedOffers)
    {
        var manager = InventoryManager.Instance();
        var market = manager == null ? null : manager->GetInventoryContainer(InventoryType.RetainerMarket);
        if (market == null || !market->IsLoaded || market->Items == null || market->Size != 20) return false;
        int occupied = 0;
        for (int index = 0; index < market->Size; index++)
        {
            var item = market->GetInventorySlot(index);
            if (item == null || item->IsSymbolic) return false;
            if (item->ItemId == 0) continue;
            if (item->Quantity <= 0 || item->Slot != index || item->Container != InventoryType.RetainerMarket) return false;
            occupied++;
        }
        if (occupied != expectedOffers) return false;
        foreach (var type in InventoryScopes.PlayerBags)
        {
            var bag = manager->GetInventoryContainer(type);
            if (bag == null || !bag->IsLoaded || bag->Items == null || bag->Size != 35) return false;
        }
        return Window("Inventory") != null || Window("InventoryLarge") != null || Window("InventoryExpansion") != null;
    }

    private int MarketOption(AtkUnitBase* menu, bool mustBeEnabled)
    {
        if (menu == null) return -1;
        var popup = &((AddonSelectString*)menu)->PopupMenu.PopupMenu;
        var list = popup->List;
        if (list == null || popup->EntryNames == null || popup->EntryCount is < 1 or > 32 ||
            list->ListLength < popup->EntryCount) return -1;
        // The sheet contains a conditional status icon followed by the label.
        // ExtractText omits the decoration on both the template and the live row.
        marketEntry ??= data.GetExcelSheet<Addon>().GetRow(2380).Text.ExtractText();
        if (marketEntry.Length == 0) return -1;
        int match = -1;
        for (int i = 0; i < popup->EntryCount; i++)
        {
            var entry = popup->EntryNames[i].Value;
            if (entry == null || new ReadOnlySeStringSpan(entry).ExtractText() != marketEntry) continue;
            if (match >= 0) return -1;
            if (mustBeEnabled)
            {
                if (list->GetItemDisabledState(i)) return -1;
                var renderer = list->GetItemRenderer(i);
                if (renderer == null || renderer->OwnerNode == null || !renderer->IsEnabled) return -1;
            }
            match = i;
        }
        return match;
    }

    public bool TryOpenMarket()
    {
        var menu = Window("SelectString");
        var option = MarketOption(menu, true);
        if (option < 0 || SaleList != 0) return false;
        menu->FireCallbackInt(option);
        return true;
    }

    public bool TryCloseMarket(nint expected)
    {
        var list = Window("RetainerSellList");
        if (list == null || (nint)list != expected || Window("RetainerSell") != null ||
            Window("ItemSearchResult") != null || Window("ItemHistory") != null ||
            Window("SelectYesno") != null || Window("ContextMenu") != null) return false;
        list->Close(true);
        return true;
    }
}
