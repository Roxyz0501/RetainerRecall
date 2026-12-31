using System.Reflection;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using RetainerRecall;

internal static class VisitChecks
{
    private const string Additional = "AutoRetainer.OnRetainerAdditionalTask";
    private const string Request = "AutoRetainer.RequestPostprocess";
    private const string Ready = "AutoRetainer.OnRetainerReadyForPostprocess";
    private const string Finish = "AutoRetainer.FinishPostprocessRequest";
    private const string Owner = "RetainerRecall";
    private const string Name = "Retainer";
    private static int passed;

    private sealed class Desk : IVisitDesk
    {
        internal int Reads, Opens, Closes;
        internal VisitRetainer Retainer = new(100, 200, 19);
        public bool MenuVisible { get; set; } = true;
        public bool AtRetainerMenu => MenuVisible;
        public nint SaleList { get; set; }
        internal nint CoveredList;
        public bool OwnListPresent(nint expected) => expected != 0 && (expected == SaleList || expected == CoveredList);
        internal bool Loaded = true;
        internal int? ObservedOffers;
        public bool SaleListLoaded(int expectedOffers) => Loaded && (ObservedOffers ?? expectedOffers) == expectedOffers;
        public VisitRetainer? ReadRetainer(string? name = null)
        {
            Reads++;
            return name == null || name == Name ? Retainer : null;
        }
        public bool TryOpenMarket() { Opens++; MenuVisible = false; return true; }
        public bool TryCloseMarket(nint list) { Closes++; SaleList = 0; return list != 0; }
    }

    private sealed class Visit : IDisposable
    {
        private readonly Dictionary<string, Delegate> listeners = [];
        public readonly Desk Desk = new();
        public readonly PatrolVisit Task;
        public bool Enabled = true, Running, HasStock = true;
        public int Scans, Begins, Cancels, Finishes;
        public long Time;
        public readonly List<string> Requests = [];
        public Visit()
        {
            var pi = VisitProxy.Create<IDalamudPluginInterface>((method, args) =>
            {
                if (method.Name == "get_InternalName") return Owner;
                if (method.Name != "GetIpcSubscriber") throw new NotSupportedException(method.Name);
                var channel = (string)args![0]!;
                return VisitProxy.Create(method.ReturnType, (gate, parameters) =>
                {
                    switch (gate.Name)
                    {
                        case "Subscribe": listeners.Add(channel, (Delegate)parameters![0]!); return null;
                        case "Unsubscribe": listeners.Remove(channel); return null;
                        case "get_HasAction": return channel == Request || channel == Finish;
                        case "InvokeAction" when channel == Request: Requests.Add((string)parameters![0]!); return null;
                        case "InvokeAction" when channel == Finish: Finishes++; return null;
                        default: throw new NotSupportedException(channel + " " + gate.Name);
                    }
                });
            });
            var log = VisitProxy.Create<IPluginLog>((_, _) => null);
            Task = new(pi, Desk, log, () => { Scans++; return HasStock; },
                () => { Begins++; Running = true; return true; }, () => Running,
                () => { Cancels++; Running = false; }, () => Enabled, () => Time);
        }
        public void Offer(string name = Name) => ((Action<string>)listeners[Additional])(name);
        public void Grant(string owner = Owner, string name = Name) =>
            ((Action<string, string>)listeners[Ready])(owner, name);
        public void Tick(int ms = 200) { Time += ms; Task.Tick(); }
        public void Dispose() => Task.Dispose();
    }

    private static void Check(bool result, string message)
    {
        if (!result) throw new Exception(message);
        passed++;
        Console.WriteLine("PASS " + message);
    }

    public static void Run()
    {
        using (var v = new Visit())
        {
            v.Enabled = false;
            v.Offer(); v.Tick();
            Check(v.Desk.Reads == 0 && v.Scans == 0 && v.Requests.Count == 0, "disabled patrol has zero native reads and IPC requests");
            v.Enabled = true;
            v.Desk.Retainer = v.Desk.Retainer with { MarketCount = 20 };
            v.Offer();
            Check(v.Scans == 0 && v.Requests.Count == 0, "full retainer skips bag scanning and turn request");
            v.Desk.Retainer = v.Desk.Retainer with { MarketCount = 19 };
            v.Offer("Other"); v.HasStock = false; v.Offer();
            Check(!v.Task.Active && v.Requests.Count == 0 && v.Scans == 1, "mismatched retainer and empty registered stock skip");
        }
        using (var v = new Visit())
        {
            v.Offer(); v.Grant("OtherPlugin"); v.Tick();
            Check(v.Requests.SequenceEqual([Owner]) && v.Finishes == 0 && v.Desk.Opens == 0, "request synchronously claims only its plugin name and waits for its grant");
            v.Grant(); v.Tick(); v.Desk.SaleList = 42; v.Desk.Loaded = false; v.Tick();
            Check(v.Desk.Opens == 1 && v.Begins == 0, "sale list opened once and unloaded market cannot start a sale");
            v.Desk.Loaded = true; v.Desk.ObservedOffers = 2; v.Tick();
            Check(v.Begins == 0 && v.Finishes == 0, "stale loaded market count waits for the selected retainer's snapshot");
            v.Desk.ObservedOffers = 19; v.Tick(); v.Tick();
            Check(v.Begins == 1 && v.Finishes == 0 && v.Running, "only loaded market under owned grant begins a single batch");
            v.Desk.SaleList = 0; v.Desk.CoveredList = 42; v.Tick();
            Check(v.Running && v.Cancels == 0, "owned market covered by a price dialog remains part of the visit");
            v.Desk.CoveredList = 0; v.Desk.SaleList = 42;
            v.Running = false; v.Tick(); v.Tick(); v.Tick();
            Check(v.Desk.Closes == 1 && v.Finishes == 0, "market list closes once and lease remains held until menu returns");
            v.Desk.MenuVisible = true; v.Tick(); v.Task.Stop(); v.Tick();
            Check(v.Finishes == 1 && !v.Task.Active, "restored menu releases exactly once");
        }
        using (var v = new Visit())
        {
            v.Offer(); v.Grant(); v.Desk.Retainer = v.Desk.Retainer with { MarketCount = 20 }; v.Tick();
            Check(!v.Task.Active && v.Finishes == 1 && v.Desk.Opens == 0, "retainer filled while waiting releases without opening market");
            v.Desk.Retainer = v.Desk.Retainer with { MarketCount = 0 };
            v.Offer(); v.Grant(); v.Tick(); v.Desk.SaleList = 11; v.HasStock = false; v.Tick(); v.Tick();
            Check(v.Begins == 0 && v.Desk.Closes == 1, "removed stock before opening completes prevents batch");
            v.Desk.MenuVisible = true; v.Tick();
            Check(v.Finishes == 2, "no-work visit hands control back after menu restoration");
        }
        using (var v = new Visit())
        {
            v.Offer(); v.Task.Stop(); v.Grant();
            Check(!v.Task.Active && v.Finishes == 1 && v.Desk.Opens == 0, "late grant after cancellation is immediately acknowledged");
            v.Offer(); v.Tick(130_000);
            Check(!v.Task.Active && v.Finishes == 1, "an ungranted request allows manual work without releasing a foreign lease");
            v.Offer(); v.Grant(); v.Tick(); v.Desk.SaleList = 42; v.Tick(); v.Grant("OtherPlugin"); v.Tick();
            Check(!v.Task.Active && v.Finishes == 1 && v.Cancels == 1, "new owner supersedes stale batch without releasing their lock");
        }
        using (var v = new Visit())
        {
            v.Offer(); v.Tick(130_000); var reads = v.Desk.Reads; v.Tick(100_000); v.Grant("OtherPlugin");
            Check(!v.Task.Active && v.Desk.Reads == reads && v.Finishes == 0, "parked ticket performs no polling or foreign grant acknowledgement");
            v.Grant(); v.Tick(); v.Desk.SaleList = 7; v.Tick();
            Check(v.Task.Active && v.Begins == 1 && v.Running, "delayed matching grant resumes a parked visit");
        }
        using (var v = new Visit())
        {
            v.Offer(); v.Tick(130_000); v.Task.Stop(); v.Grant(); v.Tick();
            Check(v.Desk.Opens == 0 && v.Finishes == 1, "manual stop invalidates a parked ticket");
            v.Offer(); v.Tick(130_000); v.Enabled = false; v.Grant(); v.Tick();
            Check(v.Desk.Opens == 0 && v.Finishes == 2, "disabled integration declines a parked grant");
            v.Enabled = true; v.Offer(); v.Tick(130_000); v.HasStock = false; v.Grant(); v.Tick();
            Check(v.Desk.Opens == 0 && v.Finishes == 3, "eligibility is rechecked before opening for a parked grant");
            v.HasStock = true; v.Offer(); v.Tick(130_000); v.Desk.Retainer = v.Desk.Retainer with { Id = 201 };
            v.Grant(); v.Tick();
            Check(v.Desk.Opens == 0 && v.Finishes == 4, "parked grant cannot act on another retainer");
        }
        using (var v = new Visit())
        {
            v.Offer(); v.Grant(); v.Tick(); v.Task.Stop(); v.Desk.MenuVisible = true; v.Tick();
            Check(v.Finishes == 0, "cancel during market transition waits for the issued open before returning ownership");
            v.Desk.SaleList = 24; v.Tick(); v.Tick();
            Check(v.Finishes == 1 && v.Begins == 0 && v.Desk.Closes == 1, "late market appearance after cancellation is closed");
            v.Offer(); v.Grant(); v.Tick(); v.Desk.SaleList = 42; v.Tick();
            v.Desk.Retainer = v.Desk.Retainer with { Character = 101 }; v.Tick();
            Check(!v.Task.Active && v.Finishes == 2 && !v.Running && v.Desk.Closes == 1, "identity change cancels without closing a foreign market window");
        }
        using (var v = new Visit())
        {
            v.Offer(); v.Grant(); v.Tick(); v.Desk.SaleList = 42; v.Tick(); v.Task.Dispose(); v.Task.Dispose();
            Check(v.Cancels == 1 && v.Finishes == 1 && v.Desk.Closes == 1, "disposing an active visit closes its list and releases once");
        }
        Console.WriteLine($"{passed} patrol visit checks passed");
    }
}

public class VisitProxy : DispatchProxy
{
    private Func<MethodInfo, object?[]?, object?> call = null!;
    public static object Create(Type type, Func<MethodInfo, object?[]?, object?> callback)
    {
        var proxy = DispatchProxy.Create(type, typeof(VisitProxy));
        ((VisitProxy)proxy).call = callback;
        return proxy;
    }
    public static T Create<T>(Func<MethodInfo, object?[]?, object?> callback) where T : class =>
        (T)Create(typeof(T), callback);
    protected override object? Invoke(MethodInfo? method, object?[]? args) => call(method!, args);
}
