using System.Diagnostics;
using System.Reflection;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using RetainerRecall;

// Headless Release measurements. No live UI, inventory, hooks or configuration.
internal static class FrameChecks
{
    private static void Measure(string name, Action tick, Func<int>? reads = null)
    {
        const int iterations = 20_000;
        for (var i = 0; i < iterations; ++i) tick();
        var times = new double[7];
        long allocated = 0;
        int initial = reads?.Invoke() ?? 0;
        for (int sample = 0; sample < times.Length; ++sample)
        {
            var bytes = GC.GetAllocatedBytesForCurrentThread();
            var start = Stopwatch.GetTimestamp();
            for (var i = 0; i < iterations; ++i) tick();
            times[sample] = Stopwatch.GetElapsedTime(start).TotalNanoseconds / iterations;
            allocated += GC.GetAllocatedBytesForCurrentThread() - bytes;
        }
        Array.Sort(times);
        var frames = times.Length * iterations;
        var calls = reads == null ? "" : $", {(reads() - initial) / (double)frames:F2} player reads";
        Console.WriteLine($"{name}: {times[3]:F1} ns, {allocated / (double)frames:F1} B{calls} per tick");
    }

    public static void Run()
    {
        static T Stub<T>() where T : class => DispatchProxy.Create<T, Dummy>();
        var player = DispatchProxy.Create<IPlayerState, FramePlayer>();
        var state = (FramePlayer)(object)player;
        var type = typeof(Plugin).Assembly.GetType("RetainerRecall.ListingService")!;
        using var service = (IDisposable)Activator.CreateInstance(type, Stub<IDalamudPluginInterface>(),
            Stub<IAddonLifecycle>(), Stub<IKeyState>(), player, Stub<IClientState>(), Stub<IGameGui>(),
            Stub<IChatGui>(), Stub<IPluginLog>(), Stub<ICondition>(), Stub<IDataManager>(),
            Stub<IGameInteropProvider>(), new Configuration(), (Func<bool>)(() => false))!;
        var tick = type.GetMethod("Tick")!.CreateDelegate<Action>(service);
        var prices = (SessionPrices)type.GetField("Prices")!.GetValue(service)!;
        Measure("Idle logged out", tick, () => state.Reads);
        state.Character = 1;
        Measure("Idle logged in", tick, () => state.Reads);
        prices.SetCharacter(1);
        prices.Remember(100, 275);
        Measure("Idle with price", tick, () => state.Reads);
        if (prices.Count != 1) throw new Exception("Price lost while idle");
        state.Character = 2;
        tick();
        if (prices.Count != 0) throw new Exception("Stale character price");

        var port = new WaitingPort();
        var recall = new RecallRun(port);
        recall.Start(Destination.Player, 1, 0);
        recall.Tick(1);
        recall.Tick(1.4);
        Measure("Recall pending", () => recall.Tick(2));
        var listing = new ListingRun(port);
        listing.Start(100, false, 275, 99, 1, 0);
        listing.Tick(1);
        listing.Tick(1.3);
        listing.Tick(1.6);
        listing.Tick(2);
        Measure("Listing pending", () => listing.Tick(3));
        Measure("Price pending", () =>
        {
            if (ListingRules.ConfirmedPriceItem(port.Frame, port.Observed, 99, 275, port.Frame.Stock[^1]) != null)
                throw new Exception("False price confirmation");
        });
        if (!recall.Running || listing.State != ListingRun.Stage.Acknowledge || port.Actions != 2)
            throw new Exception("Pending actions repeated or stopped");
    }

    private sealed class WaitingPort : IListingPort, IRecallPort
    {
        public readonly ListingFrame Frame = new(1, 1, 1,
            Enumerable.Range(0, 140).Select(i => new Stock(i / 35, i % 35, i == 139 ? 100u : 101u, 0, 120, 999)).ToArray(),
            Enumerable.Range(0, 19).Select(i => new Offer(i, 300, 0, 1, 10)).ToArray(), 20);
        private readonly Snapshot snapshot = new(1, 1, 1,
            Enumerable.Range(0, 20).Select(i => new Listing(i, 200, 3, 0)).ToArray());
        public readonly ListingFrame Observed;
        private readonly Snapshot observedSnapshot;
        private bool firstListing = true, firstRecall = true;
        public WaitingPort()
        {
            Observed = Frame with { Stock = Frame.Stock.Select(x => x with { }).ToArray(), Offers = Frame.Offers.Select(x => x with { }).ToArray() };
            observedSnapshot = snapshot with { Listings = snapshot.Listings.Select(x => x with { }).ToArray() };
        }
        public int Actions;
        public bool IsBusy => false;
        public bool Interference => false;
        public ListingFrame Read()
        {
            if (!firstListing) return Observed;
            firstListing = false;
            return Frame;
        }
        Snapshot IRecallPort.Read()
        {
            if (!firstRecall) return observedSnapshot;
            firstRecall = false;
            return snapshot;
        }
        public bool HasSpace(Destination target) => true;
        public long Count(Destination target, Listing listing) => 0;
        public void OpenRecallMenu(Listing listing) { }
        public bool SelectRecall(Destination target, Listing listing) { Actions++; return true; }
        public void ResetMenu() { }
        public void OpenMenu(Stock source) { }
        public bool SelectSale(Stock source) => true;
        public SaleDialog Dialog(Stock source) => new(1, 99, 275, 999, 999);
        public void Fill(Stock source, SaleDialog dialog, int quantity, int price) { }
        public void Confirm(Stock source, SaleDialog dialog, int quantity, int price) => Actions++;
    }
}

public class FramePlayer : DispatchProxy
{
    public ulong Character;
    public int Reads;
    protected override object Invoke(MethodInfo? method, object?[]? args)
    {
        Reads++;
        return method!.Name switch
        {
            "get_IsLoaded" => Character != 0,
            "get_ContentId" => Character,
            _ => throw new NotSupportedException(method.Name)
        };
    }
}
