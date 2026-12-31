namespace RetainerRecall;

public sealed record Stock(int Inventory, int Slot, uint ItemId, byte Flags, int Quantity, int StackSize);
public sealed record Offer(int Slot, uint ItemId, byte Flags, int Quantity, long Price);
public sealed record ListingFrame(ulong Character, ulong Retainer, nint Window, Stock[] Stock, Offer[] Offers, int Capacity);
public sealed record SaleDialog(nint Address, int Quantity, int Price, int MaxQuantity, int MaxPrice);

public sealed class SessionPrices
{
    private ulong character;
    private readonly Dictionary<uint, (int Price, double Order)> prices = [];
    private double sequence;
    public int Count => prices.Count;
    public void SetCharacter(ulong value) { if (value == character && value != 0) return; character = value; prices.Clear(); }
    public void Clear() { character = 0; prices.Clear(); }
    public bool TryGet(uint item, out int price) { var found = prices.TryGetValue(item, out var value); price = value.Price; return found; }
    public void Remember(uint item, int price, double? order = null)
    {
        var stamp = order ?? ++sequence;
        if (character == 0 || item == 0 || price is <= 0 or > 999999999 || !double.IsFinite(stamp)) return;
        if (prices.TryGetValue(item, out var previous) && previous.Order > stamp) return;
        prices[item] = (price, stamp);
    }
}

public static class StackLimitPolicy
{
    public static int ReadMarketbuddy(string json)
    {
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        var root = doc.RootElement;
        var enabled = root.GetProperty("UseMaxStackSize").GetBoolean();
        var count = root.GetProperty("MaximumStackSize").GetInt32();
        if (count is < 1 or > 9999) throw new LocalizedException(L.M("MarketRange"));
        return enabled ? count : 99;
    }
}

public static class ListingRules
{
    public static Stock? Next(IEnumerable<Stock> stocks, uint item, bool retainer, int limit) => stocks
        .Where(x => x.ItemId == item && x.Quantity > 0 && (x.Inventory >= 10000) == retainer)
        .OrderByDescending(x => x.Quantity >= Math.Min(limit, x.StackSize))
        .ThenByDescending(x => x.Quantity).ThenBy(x => x.Inventory).ThenBy(x => x.Slot).FirstOrDefault();
    public static int Quantity(Stock stock, int limit) => Math.Min(stock.Quantity, Math.Min(stock.StackSize, limit));
    public static bool SameSession(ListingFrame a, ListingFrame b) => a.Character == b.Character && a.Retainer == b.Retainer && a.Window == b.Window;
    public static bool HasExpectedAddition(ListingFrame before, ListingFrame after, Stock item, int quantity, int price) =>
        after.Offers.Length == before.Offers.Length + 1 && before.Offers.All(after.Offers.Contains) &&
        after.Offers.Except(before.Offers).Single() is var added && added.ItemId == item.ItemId && added.Flags == item.Flags && added.Quantity == quantity && added.Price == price;
    public static bool HasExpectedStockChange(ListingFrame before, ListingFrame after, Stock source, int quantity)
    {
        if (quantity <= 0 || source.Quantity < quantity ||
            after.Stock.Length != before.Stock.Length - (source.Quantity == quantity ? 1 : 0)) return false;
        var index = 0;
        var found = false;
        foreach (var old in before.Stock)
        {
            if (old == source)
            {
                if (found) return false;
                found = true;
                if (source.Quantity == quantity) continue;
                var changed = after.Stock[index++];
                if (changed.Inventory != source.Inventory || changed.Slot != source.Slot ||
                    changed.ItemId != source.ItemId || changed.Flags != source.Flags ||
                    changed.StackSize != source.StackSize || changed.Quantity != source.Quantity - quantity) return false;
            }
            else if (index >= after.Stock.Length || after.Stock[index++] != old) return false;
        }
        return found;
    }
    public static uint? ConfirmedPriceItem(ListingFrame before, ListingFrame after, int quantity, int price, Stock? source = null)
    {
        if (!SameSession(before, after) || quantity <= 0 || price <= 0 || after.Offers.Length != before.Offers.Length + 1) return null;
        // An offer update alone can be a price edit or an unrelated server update.
        // Require one new offer and the exact source-slot decrement, just as automation does.
        if (source != null)
            return HasExpectedAddition(before, after, source, quantity, price) &&
                HasExpectedStockChange(before, after, source, quantity) ? source.ItemId : null;
        foreach (var candidate in before.Stock)
        {
            if (candidate.Quantity < quantity) continue;
            if (HasExpectedAddition(before, after, candidate, quantity, price) &&
                HasExpectedStockChange(before, after, candidate, quantity)) return candidate.ItemId;
        }
        return null;
    }
}

internal interface IListingReader
{
    ListingFrame? Read(bool fromRetainer);
}

// One observation per scope within the read-only part of a single Tick.
// A failed read also belongs to this tick. Never retry it before deciding to stop.
internal ref struct ListingReads(IListingReader reader)
{
    private ListingFrame? player, retainer;
    private bool playerRead, retainerRead;

    public ListingFrame? Get(bool fromRetainer)
    {
        ref var frame = ref (fromRetainer ? ref retainer : ref player);
        ref var read = ref (fromRetainer ? ref retainerRead : ref playerRead);
        if (!read)
        {
            frame = reader.Read(fromRetainer);
            read = true;
        }
        return frame;
    }
}

public interface IListingPort
{
    ListingFrame? Read();
    bool Interference { get; }
    void OpenMenu(Stock source);
    bool SelectSale(Stock source);
    SaleDialog? Dialog(Stock source);
    void Fill(Stock source, SaleDialog dialog, int quantity, int price);
    void Confirm(Stock source, SaleDialog dialog, int quantity, int price);
}

public interface IPatrolQuote
{
    void Begin(Stock source, SaleDialog dialog);
    // Null while the request is pending, zero for a completed unsuccessful attempt.
    int? Poll(Stock source, SaleDialog dialog);
    void Reset();
}

public interface IPatrolListingPort : IListingPort
{
    bool CanEditSale(SaleDialog dialog);
    void CloseSale(Stock source, SaleDialog dialog);
}

public sealed partial class ListingRun(IListingPort port)
{
    public enum Stage { Idle, Delay, Menu, Dialog, Verify, Acknowledge, Quote, RetryQuote, BeforeSkip, SkipDialog }
    public Stage State { get; private set; }
    public bool Running => State != Stage.Idle;
    public Text Status { get; private set; } = L.M("ListingIdle");
    public int Completed { get; private set; }
    private ListingFrame? before;
    private Stock? source;
    private uint item;
    private bool retainer;
    private int price, limit, quantity;
    private double next, deadline, delay, restartAfter;
    private nint dialogAddress;
    public void Start(uint itemId, bool fromRetainer, int savedPrice, int stackLimit, double seconds, double now)
    {
        if (Running) return;
        if (now < restartAfter) { Status = L.M("ListingPending"); return; }
        before = port.Read();
        if (before == null || port.Interference) { Stop(L.M("OpenSaleList")); return; }
        if (savedPrice is <= 0 or > 999999999 || stackLimit is < 1 or > 9999) { Stop(L.M("InvalidPriceQuantity")); return; }
        item = itemId; retainer = fromRetainer; price = savedPrice; limit = stackLimit;
        delay = double.IsFinite(seconds) ? Math.Clamp(seconds, 0.1, 30) : 1.5;
        Completed = 0; State = Stage.Delay; next = now + delay;
        Status = L.M("ListingStart", price, limit);
    }
    public void Stop(Text? reason = null)
    {
        if (State == Stage.Acknowledge) restartAfter = Math.Max(restartAfter, deadline);
        State = Stage.Idle; before = null; source = null; Status = reason ?? L.M("ListingStopped");
        EndPatrol();
    }
    public void Tick(double now)
    {
        if (!Running || before == null) return;
        Tick(now, port.Read());
    }
    internal void Tick(double now, ListingFrame? current)
    {
        if (!Running || before == null) return;
        if (current == null || !ListingRules.SameSession(before, current)) { Stop(L.M("ListingSessionChanged")); return; }
        if (port.Interference) { Stop(L.M("ListingInterference")); return; }
        if (State == Stage.Acknowledge)
        {
            var added = ListingRules.HasExpectedAddition(before, current, source!, quantity, price);
            var unchanged = before.Stock.AsSpan().SequenceEqual(current.Stock);
            var removed = !unchanged && ListingRules.HasExpectedStockChange(before, current, source!, quantity);
            if (added && removed)
            {
                Completed++; before = current; source = null; State = Stage.Delay; next = now + delay;
                Status = L.M("ListingProgress", Completed, price);
            }
            else if ((!added && !before.Offers.AsSpan().SequenceEqual(current.Offers)) || (!removed && !unchanged))
                Stop(L.M("UnexpectedStock"));
            else if (now >= deadline) Stop(L.M("ListingTimeout"));
            return;
        }
        if (!before.Offers.AsSpan().SequenceEqual(current.Offers) || !before.Stock.AsSpan().SequenceEqual(current.Stock)) { Stop(L.M("StockChanged")); return; }
        if (now < next) return;
        if (State != Stage.Delay && State != Stage.Quote && now >= deadline) { Stop(L.M("DialogTimeout")); return; }
        switch (State)
        {
            case Stage.Delay:
                if (current.Offers.Length >= current.Capacity) { Stop(L.M("SlotsFull", Completed)); return; }
                source = patrolQuote == null ? ListingRules.Next(current.Stock, item, retainer, limit) : NextPatrolStock(current);
                if (source == null) { Stop(L.M("ListingDone", Completed)); return; }
                quantity = ListingRules.Quantity(source, limit);
                State = Stage.Menu; deadline = now + 10; next = now + 0.2;
                port.OpenMenu(source);
                break;
            case Stage.Menu:
                if (port.SelectSale(source!) && State == Stage.Menu) { State = Stage.Dialog; deadline = now + 10; next = now + 0.2; }
                break;
            case Stage.Dialog:
                var dialog = port.Dialog(source!);
                if (dialog == null) return;
                dialogAddress = dialog.Address;
                if (patrolQuote != null && price == 0)
                    StartLookup(dialog, now);
                else
                    FillDialog(dialog, now);
                break;
            case Stage.Quote:
            case Stage.RetryQuote:
            case Stage.BeforeSkip:
            case Stage.SkipDialog:
                TickLookup(now);
                break;
            case Stage.Verify:
                var ready = port.Dialog(source!);
                if (ready == null || ready.Address != dialogAddress || ready.Quantity != quantity || ready.Price != price)
                { Stop(L.M("VerifyFailed")); return; }
                State = Stage.Acknowledge; deadline = now + 15;
                port.Confirm(source!, ready, quantity, price);
                break;
        }
    }
    private void FillDialog(SaleDialog dialog, double now)
    {
        if (quantity > dialog.MaxQuantity || price <= 0 || price > dialog.MaxPrice) { Stop(L.M("GameLimit")); return; }
        State = Stage.Verify; next = now + 0.3; deadline = now + 10;
        port.Fill(source!, dialog, quantity, price);
    }
}
