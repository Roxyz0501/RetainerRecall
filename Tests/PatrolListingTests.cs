using RetainerRecall;

internal static class PatrolListingTests
{
    private static readonly Stock A = new(0, 0, 11, 0, 4, 99);
    private static readonly Stock B = new(1, 0, 22, 0, 2, 99);

    private sealed class Port(params Stock[] stock) : IPatrolListingPort
    {
        public ListingFrame Frame = new(7, 8, 9, stock, [], 20);
        public SaleDialog? Sale;
        public bool Ack = true;
        public readonly List<(uint Item, int Price)> Submitted = [];
        public int Opened, Closed, CoveredFrames;
        public ListingFrame Read() => Frame;
        public bool Interference { get; set; }
        public void OpenMenu(Stock source) { Opened++; }
        public bool SelectSale(Stock source) { Sale = new(123, 1, 17, 99, 99999); return true; }
        public SaleDialog? Dialog(Stock source) => Sale;
        public bool CanEditSale(SaleDialog dialog)
        {
            if (CoveredFrames == 0) return true;
            CoveredFrames--; return false;
        }
        public void Fill(Stock source, SaleDialog dialog, int qty, int price) => Sale = dialog with { Quantity = qty, Price = price };
        public void CloseSale(Stock source, SaleDialog dialog) { Sale = null; Closed++; }
        public void Confirm(Stock source, SaleDialog dialog, int qty, int price)
        {
            Submitted.Add((source.ItemId, price)); Sale = null;
            if (!Ack) return;
            Frame = Frame with
            {
                Stock = Frame.Stock.Select(s => s == source ? s with { Quantity = s.Quantity - qty } : s)
                    .Where(s => s.Quantity > 0).ToArray(),
                Offers = [..Frame.Offers, new(Frame.Offers.Length, source.ItemId, source.Flags, qty, price)]
            };
        }
    }

    private sealed class Quotes(params int?[] results) : IPatrolQuote
    {
        public readonly List<uint> Requests = [];
        public void Begin(Stock source, SaleDialog dialog) => Requests.Add(source.ItemId);
        public int? Poll(Stock source, SaleDialog dialog) => results[Requests.Count - 1];
        public void Reset() { }
    }

    public static void Run(Action<bool, string> check)
    {
        var notices = new List<Text>();
        static void Pump(ListingRun run, int start = 0)
        {
            for (int i = start; i < start + 1200 && run.Running; i++) run.Tick(i * 0.1);
        }
        var p = new Port(A, B, A with { Inventory = 2, Quantity = 1, Flags = 1 }, A with { Inventory = 3200 });
        var r = new ListingRun(p);
        var q = new Quotes(151, 27);
        check(r.StartPatrol([22, 11, 22], q, 2, 0.1, 0, notices.Add), "registered bag stock accepted");
        Pump(r);
        check(r.Completed == 4 && q.Requests.SequenceEqual([22u,11u]) &&
            p.Submitted.SequenceEqual([(22u,151),(11u,27),(11u,27),(11u,27)]),
            "new item gets a fresh quote and consecutive NQ/HQ stacks reuse one price");
        check(p.Frame.Stock.Length == 1 && p.Frame.Stock[0].Inventory == 3200, "armoury excluded");
        q = new(559);
        p.Frame = p.Frame with { Retainer = 10, Stock = [A], Offers = [] };
        check(r.StartPatrol([11], q, 4, 0.1, 200, notices.Add), "next retainer starts");
        Pump(r, 2000);
        check(q.Requests.Count == 1 && p.Submitted[^1] == (11u,559), "fresh quote on next retainer");

        var offers = Enumerable.Range(0, 20).Select(i => new Offer(i, 111, 0, 1, 12)).ToArray();
        p = new(A); p.Frame = p.Frame with { Offers = offers }; r = new(p); q = new(200);
        check(!r.StartPatrol([11], q, 1, 0.1, 0, notices.Add) && p.Opened == 0 && q.Requests.Count == 0,
            "twenty occupied slots cause zero dialogs and price requests");
        p.Frame = p.Frame with { Offers = offers[..19] };
        r.StartPatrol([11], q, 1, 0.1, 0, notices.Add);
        Pump(r);
        check(r.Completed == 1 && p.Opened == 1 && p.Frame.Offers.Length == 20, "last available slot exactly once");
        p = new(A,B) { CoveredFrames = 3 }; r = new(p); q = new(null, 0, 0, 401);
        r.StartPatrol([11,22], q, 4, 0.1, 0, notices.Add); Pump(r);
        check(q.Requests.SequenceEqual([11u,11u,11u,22u]) && p.Closed == 1 &&
            p.Submitted.SequenceEqual([(22u,401)]) && notices.Count == 1 && p.CoveredFrames == 0,
            "timeout and unsuccessful lookups back off and skip only the unavailable item");
        p = new(A); r = new(p); q = new(0, 731);
        r.StartPatrol([11], q, 2, 0.1, 0, notices.Add); Pump(r);
        check(q.Requests.Count == 2 && p.Submitted.SequenceEqual([(11u,731),(11u,731)]),
            "successful retry supplies both listings without reading the default dialog price");
        p = new(A) { Ack = false }; r = new(p); q = new(23);
        r.StartPatrol([11], q, 1, 0.1, 0, notices.Add); Pump(r);
        check(!r.Running && r.Completed == 0 && p.Submitted.Count == 1 && q.Requests.Count == 1,
            "unknown sale outcome never retries the confirmation");
        p = new(A); r = new(p); q = new((int?)null);
        r.StartPatrol([11], q, 1, 0.1, 0, notices.Add);
        for (int i = 0; i < 30 && r.State != ListingRun.Stage.Quote; i++) r.Tick(i * 0.2);
        p.Frame = p.Frame with { Character = 55 }; r.Tick(8);
        check(!r.Running && p.Submitted.Count == 0 && q.Requests.Count == 1, "character change discards pending quote");
        p = new(A with { Inventory = 10000 }); r = new(p);
        check(!r.StartPatrol([11], q, 1, 0.1, 0, notices.Add), "retainer inventory is outside allowlist scope");
    }
}
