using System.Diagnostics;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Game.ClientState.Keys;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Dalamud.Hooking;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace RetainerRecall;

internal sealed unsafe class ListingService : IDisposable
{
    private readonly IDalamudPluginInterface pi;
    private readonly IAddonLifecycle lifecycle;
    private readonly IKeyState keys;
    private readonly IPlayerState player;
    private readonly IClientState client;
    private readonly IGameGui gui;
    private readonly IChatGui chat;
    private readonly IPluginLog log;
    private readonly Configuration config;
    private readonly Func<bool> recallBusy;
    private readonly ListingGamePort port;
    private PatrolQuote? patrolQuote;
    private double nextPatrolRead;
    public Func<bool>? VisitActive;
    private delegate void OpenContextDelegate(AgentInventoryContext* agent, InventoryType inventory, int slot, int argument, uint owner);
    private Hook<OpenContextDelegate>? contextHook;
    public readonly ListingRun Run;
    public readonly SessionPrices Prices = new();
    private Stock? requested;
    private ListingFrame? requestedFrame;
    private bool locked;
    private bool sessionChecked;
    private readonly List<PriceCapture> captures = [];
    private sealed record PriceCapture(ListingFrame Before, Stock Source, int Quantity, int Price, double ConfirmedAt, double Deadline);
    private static double Now => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;
    public Text QuantitySource { get; private set; } = L.M("UnknownQuantity");
    public bool Busy => Run.Running || requested != null;

    public ListingService(IDalamudPluginInterface pi, IAddonLifecycle lifecycle, IKeyState keys, IPlayerState player, IClientState client, IGameGui gui, IChatGui chat, IPluginLog log, ICondition condition, IDataManager data, IGameInteropProvider interop, Configuration config, Func<bool> recallBusy)
    {
        this.pi = pi; this.lifecycle = lifecycle; this.keys = keys; this.player = player; this.client = client;
        this.gui = gui; this.chat = chat; this.log = log; this.config = config; this.recallBusy = recallBusy;
        port = new(gui, player, condition, data); Run = new(port);
        port.Comparing = () => port.Patrol && Run.State is ListingRun.Stage.Quote or ListingRun.Stage.RetryQuote or ListingRun.Stage.BeforeSkip;
        Prices.SetCharacter(player.IsLoaded ? player.ContentId : 0);
        try
        {
            var address = (nint)AgentInventoryContext.MemberFunctionPointers.OpenForItemSlot;
            if (address == 0) throw new LocalizedException(L.M("ContextUnavailable"));
            contextHook = interop.HookFromAddress<OpenContextDelegate>(address, ContextOpened);
            contextHook.Enable();
        }
        catch (Exception e)
        {
            contextHook?.Dispose(); contextHook = null;
            Error(L.M("ShortcutInit"), e);
        }
        lifecycle.RegisterListener(AddonEvent.PreReceiveEvent, "RetainerSell", BeforeSellEvent);
        lifecycle.RegisterListener(AddonEvent.PreFinalize, "RetainerSell", SaleClosing);
        lifecycle.RegisterListener(AddonEvent.PreFinalize, "RetainerSellList", ListClosed);
        client.Logout += Logout;
    }
    private void Logout(int type, int code) { Stop(L.M("LoggedOut")); Prices.Clear(); captures.Clear(); }
    private void ListClosed(AddonEvent type, AddonArgs args) { Stop(L.M("ListingClosed")); captures.Clear(); }
    private void ContextOpened(AgentInventoryContext* agent, InventoryType inventory, int slot, int argument, uint owner)
    {
        // PostSetup runs inside this call, before the inventory target may be finalized.
        // Observe input before the original call, then inspect its completed ordinary menu.
        var trigger = false;
        try { trigger = config.EnableListing && !Busy && VisitActive?.Invoke() != true && !recallBusy() && ListingGamePort.AllowedInventory(inventory) && ModifierHeld(); }
        catch (Exception e) { log.Warning(e, "Could not read listing shortcut"); }
        contextHook!.Original(agent, inventory, slot, argument, owner);
        if (!trigger) return;
        try
        {
            if (!port.Visible("RetainerSellList")) return;
            var source = port.ContextSource(inventory, slot, owner, out var frame);
            if (source == null) { Error(L.M("SourceUnavailable")); return; }
            Prices.SetCharacter(player.IsLoaded ? player.ContentId : 0);
            if (!Prices.TryGet(source.ItemId, out _)) { Error(L.M("NoPrice")); return; }
            requested = source;
            requestedFrame = frame;
            log.Information("Listing shortcut accepted for inventory {Inventory}, slot {Slot}", inventory, slot);
        }
        catch (Exception e) { Error(L.M("ShortcutTarget"), e); }
    }
    private bool ModifierHeld() => keys[config.ListingKey switch
    {
        ListingKey.LeftAlt => VirtualKey.LMENU, ListingKey.RightControl => VirtualKey.RCONTROL,
        ListingKey.LeftControl => VirtualKey.LCONTROL, ListingKey.RightShift => VirtualKey.RSHIFT,
        ListingKey.LeftShift => VirtualKey.LSHIFT, _ => VirtualKey.RMENU,
    }];

    private void BeforeSellEvent(AddonEvent type, AddonArgs args)
    {
        try
        {
            var evt = (AddonReceiveEventArgs)args;
            var addon = (AddonRetainerSell*)args.Addon.Address;
            if (addon == null || addon->Confirm == null || addon->Confirm->OwnerNode == null || addon->Quantity == null || addon->AskingPrice == null || (byte)evt.AtkEventType != (byte)AtkEventType.ButtonClick) return;
            var registered = addon->Confirm->OwnerNode->AtkEventManager.Event;
            var matched = false;
            for (var i = 0; registered != null && i < 32; i++, registered = registered->NextEvent)
                if (registered->State.EventType == AtkEventType.ButtonClick && registered->Param == evt.EventParam && registered->Listener == (AtkEventListener*)addon) { matched = true; break; }
            if (!matched || !addon->Confirm->IsEnabled) return;
            CaptureSale(addon);
        }
        catch (Exception e) { log.Warning(e, "Could not observe listing confirmation"); }
    }
    private void SaleClosing(AddonEvent type, AddonArgs args)
    {
        // Also cover UI callback-based confirmation. Closing/cancelling alone never teaches a price:
        // a matching successful market update must still arrive within the same session.
        try { CaptureSale((AddonRetainerSell*)args.Addon.Address); }
        catch (Exception e) { log.Warning(e, "Could not observe closing sale dialog"); }
    }
    private void CaptureSale(AddonRetainerSell* addon)
    {
            if (port.Patrol) return;
            if (addon == null || addon->Quantity == null || addon->AskingPrice == null) return;
            var agent = RetainerAgentState.Instance();
            if (agent == null || agent->RetainerSellAddonId != addon->Id || agent->SellItemInventorySlot < 0 || !ListingGamePort.AllowedInventory(agent->SellItemInventoryType)) return;
            // Manual listings need their actual source scope, independent of the last shortcut.
            var before = port.Read(InventoryScopes.RetainerBags.Contains(agent->SellItemInventoryType));
            if (before == null || addon->Quantity->Value <= 0 || addon->AskingPrice->Value <= 0) return;
            var source = before.Stock.SingleOrDefault(x => x.Inventory == (int)agent->SellItemInventoryType && x.Slot == agent->SellItemInventorySlot);
            if (source == null || source.Quantity < addon->Quantity->Value) return;
            Prices.SetCharacter(before.Character);
            var now = Now;
            captures.Add(new(before, source, addon->Quantity->Value, addon->AskingPrice->Value, now, now + 15));
            if (captures.Count > 20) captures.RemoveAt(0);
    }

    private bool MarketbuddyLoaded => pi.InstalledPlugins.Any(x => x.InternalName == "Marketbuddy" && x.IsLoaded);
    public bool EligibleForPatrol() =>
        config.EnablePatrolListing && config.PatrolItemIds.Count > 0 && !Busy && !recallBusy() &&
        MarketbuddyLoaded && port.HasPatrolStock(config.PatrolItemIds);

    public bool BeginPatrol(IMarketBoard market)
    {
        if (!EligibleForPatrol() || !port.PreparePatrol()) return false;
        try
        {
            if (pi.GetIpcSubscriber<string, bool>("Marketbuddy.IsLocked").InvokeFunc(null!))
                throw new LocalizedException(L.M("MarketLock"));
            var json = File.ReadAllText(Path.Combine(pi.ConfigFile.DirectoryName!, "Marketbuddy.json"));
            patrolQuote ??= new(market, gui);
            patrolQuote.LoadSettings(json);
            var limit = config.UseMarketbuddyLimit ? StackLimitPolicy.ReadMarketbuddy(json) : Math.Clamp(config.ListingStackLimit, 1, 9999);
            LockMarketbuddy();
            if (!locked) throw new LocalizedException(L.M("PatrolProviderUnavailable"));
            nextPatrolRead = 0;
            if (Run.StartPatrol(config.PatrolItemIds, patrolQuote, limit, config.ListingDelaySeconds, Now,
                message => chat.Print($"[Retainer Listing Helper] {message}"))) return true;
            EndPatrol();
        }
        catch (Exception e) { Error(e is LocalizedException ? L.From(e) : L.M("PatrolProviderUnavailable"), e); }
        return false;
    }

    private void EndPatrol()
    {
        try { port.EndPatrol(); }
        finally { UnlockMarketbuddy(); }
    }
    private int ReadLimit()
    {
        if (!config.UseMarketbuddyLimit || !MarketbuddyLoaded) { QuantitySource = L.M("LocalQuantity"); return Math.Clamp(config.ListingStackLimit, 1, 9999); }
        // The overlay saves both fields on every change. Read only these saved settings; never modify them.
        var path = Path.Combine(pi.ConfigFile.DirectoryName!, "Marketbuddy.json");
        var value = StackLimitPolicy.ReadMarketbuddy(File.ReadAllText(path));
        QuantitySource = L.M("MarketQuantity", value);
        return value;
    }
    private void LockMarketbuddy()
    {
        if (!MarketbuddyLoaded) return;
        pi.GetIpcSubscriber<string, bool>("Marketbuddy.Lock").InvokeFunc("RetainerRecall");
        locked = true;
        if (!pi.GetIpcSubscriber<string, bool>("Marketbuddy.IsLocked").InvokeFunc("RetainerRecall")) throw new LocalizedException(L.M("MarketLock"));
    }
    private void UnlockMarketbuddy()
    {
        if (!locked) return;
        try { pi.GetIpcSubscriber<string, bool>("Marketbuddy.Unlock").InvokeFunc("RetainerRecall"); }
        catch (Exception e) { log.Warning(e, "Could not release Marketbuddy lock"); }
        finally { locked = false; }
    }
    public void Tick()
    {
        // Both capture and shortcut handlers refresh the character before using prices.
        // Logout is also observed independently. Keep polling while any session data matters.
        var idle = !Busy && !locked && captures.Count == 0;
        if (idle && sessionChecked && Prices.Count == 0) return;
        try
        {
            var character = player.IsLoaded ? player.ContentId : 0;
            Prices.SetCharacter(character);
            sessionChecked = true;
            if (character == 0) { Stop(L.M("LoggedOut")); captures.Clear(); return; }
            if (idle) return;
            if (port.Patrol)
            {
                var now = Now;
                if (now < nextPatrolRead) return;
                nextPatrolRead = now + 0.12;
                if (!config.EnablePatrolListing) { Stop(); return; }
                if (Run.State == ListingRun.Stage.Verify &&
                    (!MarketbuddyLoaded || !pi.GetIpcSubscriber<string, bool>("Marketbuddy.IsLocked").InvokeFunc("RetainerRecall")))
                    throw new LocalizedException(L.M("PatrolProviderUnavailable"));
            }
            var reads = new ListingReads(port);
            for (var i = 0; i < captures.Count;)
            {
                var capture = captures[i];
                var observed = reads.Get(capture.Source.Inventory >= 10000);
                if (Now >= capture.Deadline || observed == null || !ListingRules.SameSession(capture.Before, observed)) { captures.RemoveAt(i); continue; }
                var item = ListingRules.ConfirmedPriceItem(capture.Before, observed, capture.Quantity, capture.Price, capture.Source);
                if (item == null) { i++; continue; }
                Prices.Remember(item.Value, capture.Price, capture.ConfirmedAt);
                captures.RemoveAt(i);
            }
            if (requested is { } source)
            {
                var frame = reads.Get(port.FromRetainer);
                var original = requestedFrame;
                requested = null;
                requestedFrame = null;
                if (recallBusy()) throw new LocalizedException(L.M("RecallBusy"));
                if (port.Visible("RetainerSell")) throw new LocalizedException(L.M("ShortcutConflict"));
                if (frame == null || original == null || !ListingRules.SameSession(frame, original) || !frame.Stock.Contains(source) || !Prices.TryGet(source.ItemId, out var price)) throw new LocalizedException(L.M("RequestChanged"));
                var limit = ReadLimit();
                LockMarketbuddy();
                port.DismissInitialMenu();
                // Start reads again after IPC and UI callbacks, then waits for the first delay.
                Run.Start(source.ItemId, source.Inventory >= 10000, price, limit, config.ListingDelaySeconds, Now);
            }
            else if (Run.Running)
            {
                Run.Tick(Now, reads.Get(port.FromRetainer));
                if (!Run.Running) chat.Print($"[Retainer Listing Helper] {Run.Status}");
            }
            if (!Busy) EndPatrol();
        }
        catch (Exception e) { Error(L.From(e), e); }
    }
    private void Error(Text message, Exception? error = null)
    {
        captures.Clear(); // Do not retry the same failed observation every frame.
        Stop(message);
        chat.PrintError($"[Retainer Listing Helper] {message}");
        if (error != null) log.Warning(error, "Listing automation stopped");
    }
    public void Stop(Text? message = null)
    {
        requested = null; requestedFrame = null;
        try { Run.Stop(message); } finally { EndPatrol(); }
    }
    public void Dispose()
    {
        Stop(); Prices.Clear(); captures.Clear();
        patrolQuote?.Dispose();
        contextHook?.Dispose(); contextHook = null;
        lifecycle.UnregisterListener(AddonEvent.PreReceiveEvent, "RetainerSell", BeforeSellEvent);
        lifecycle.UnregisterListener(AddonEvent.PreFinalize, "RetainerSell", SaleClosing);
        lifecycle.UnregisterListener(AddonEvent.PreFinalize, "RetainerSellList", ListClosed);
        client.Logout -= Logout;
    }
}
