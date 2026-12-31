namespace RetainerRecall;

public sealed partial class ListingRun
{
    private IPatrolQuote? patrolQuote;
    private uint[] patrolItems = [];
    private int itemIndex, attempts;
    private Action<Text>? patrolNotice;

    public bool StartPatrol(IEnumerable<uint> registered, IPatrolQuote quote, int stackLimit, double seconds,
        double now, Action<Text> notice)
    {
        if (Running || now < restartAfter || port is not IPatrolListingPort || stackLimit is < 1 or > 9999) return false;
        var frame = port.Read();
        if (frame == null || frame.Capacity != 20 || frame.Offers.Length >= 20 || port.Interference) return false;
        var available = frame.Stock.Where(IsBagStock).Select(x => x.ItemId).ToHashSet();
        patrolItems = registered.Where(available.Contains).Distinct().ToArray();
        if (patrolItems.Length == 0) return false;
        before = frame; patrolQuote = quote; patrolNotice = notice;
        itemIndex = attempts = price = Completed = 0;
        retainer = false; limit = stackLimit;
        delay = double.IsFinite(seconds) ? Math.Clamp(seconds, 0.1, 30) : 1.5;
        next = now + delay; State = Stage.Delay; Status = L.M("PatrolProgress");
        return true;
    }

    // Inventory1..Inventory4 are the four ordinary player bags.
    private static bool IsBagStock(Stock stock) => stock.Inventory is >= 0 and <= 3;

    private Stock? NextPatrolStock(ListingFrame current)
    {
        while (itemIndex < patrolItems.Length)
        {
            var stock = ListingRules.Next(current.Stock.Where(IsBagStock), patrolItems[itemIndex], false, limit);
            if (stock != null) return stock;
            AdvanceItem();
        }
        return null;
    }

    private void AdvanceItem()
    {
        itemIndex++;
        price = attempts = 0;
    }

    private void StartLookup(SaleDialog dialog, double now)
    {
        attempts++;
        State = Stage.Quote; deadline = now + 10; next = now + 0.2;
        Status = L.M("PatrolProgress");
        patrolQuote!.Begin(source!, dialog);
    }

    private void TickLookup(double now)
    {
        var dialog = port.Dialog(source!);
        if (State == Stage.SkipDialog)
        {
            if (dialog != null) return;
            AdvanceItem();
            State = Stage.Delay; next = now + delay;
            return;
        }
        if (dialog == null || dialog.Address != dialogAddress) { Stop(L.M("SaleDialogMismatch")); return; }
        var patrolPort = (IPatrolListingPort)port;
        if (State is Stage.RetryQuote or Stage.BeforeSkip)
        {
            // Closing the comparison can take more than one framework update.
            if (!patrolPort.CanEditSale(dialog)) return;
            if (State == Stage.RetryQuote) StartLookup(dialog, now);
            else
            {
                State = Stage.SkipDialog; deadline = now + 5; next = now + 0.2;
                patrolPort.CloseSale(source!, dialog);
            }
            return;
        }
        var result = patrolQuote!.Poll(source!, dialog);
        if (result == null && now < deadline) { next = now + 0.15; return; }
        if (result is > 0)
        {
            price = result.Value;
            FillDialog(dialog, now);
            return;
        }
        patrolQuote.Reset();
        if (attempts < 3)
        {
            State = Stage.RetryQuote; next = now + attempts * 1.5; deadline = next + 10;
            return;
        }
        Status = L.M("PatrolPriceFailed", source!.ItemId);
        patrolNotice!(Status);
        State = Stage.BeforeSkip; deadline = now + 5; next = now + 0.2;
    }

    private void EndPatrol()
    {
        var quote = patrolQuote;
        patrolQuote = null; patrolItems = []; patrolNotice = null;
        quote?.Reset();
    }
}
