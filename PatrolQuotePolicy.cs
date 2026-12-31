using System.Text.Json;

namespace RetainerRecall;

internal sealed record PatrolQuotePolicy(int Gil, bool UsePercent, int Percent, bool Round, int Multiple)
{
    internal const int MaxPrice = 999_999_999;

    public static PatrolQuotePolicy Read(string json)
    {
        using var document = JsonDocument.Parse(json);
        var settings = document.RootElement;
        var policy = new PatrolQuotePolicy(
            settings.GetProperty("UndercutPrice").GetInt32(),
            settings.GetProperty("UndercutUsePercent").GetBoolean(),
            settings.GetProperty("UndercutPercent").GetInt32(),
            settings.GetProperty("EnablePriceRounding").GetBoolean(),
            settings.GetProperty("PriceRoundingMultiple").GetInt32());
        if (policy.Gil < 0 || policy.Percent is < 0 or > 99 || policy.Multiple < 1)
            throw new FormatException("Invalid Marketbuddy pricing settings.");
        return policy;
    }

    public int Apply(int lowest)
    {
        if (lowest is < 1 or > MaxPrice) throw new ArgumentOutOfRangeException(nameof(lowest));
        // Marketbuddy uses a single-precision percentage and truncates the resulting unit price.
        long price = UsePercent ? (int)(lowest * (1f - Percent / 100f)) : (long)lowest - Gil;
        if (Round)
        {
            price -= price % Multiple;
            if (price >= lowest) price -= Multiple;
        }
        return (int)Math.Clamp(price, 1, MaxPrice);
    }
}

internal readonly record struct QuoteRow(ulong Id, uint Item, uint UnitPrice, uint Quantity);

// Each instance is subscribed for exactly one click on Compare. It never holds character data.
internal sealed class PatrolQuotePages(uint item)
{
    private readonly Dictionary<ulong, QuoteRow> listings = new(100);
    private int? sequence;
    private bool invalid;

    // Marketboard requests return at most 100 offers, up to 10 per event. An old sequence
    // may still be delivered during a retry. The caller filters it before accepting the page.
    public void Add(int request, ReadOnlySpan<QuoteRow> batch)
    {
        if (invalid) return;
        if (sequence != null && sequence != request || batch.Length is 0 or > 10)
        {
            invalid = true;
            return;
        }
        sequence = request;
        foreach (var row in batch)
        {
            if (row.Item != item || row.Id == 0 || row.Quantity == 0 ||
                row.UnitPrice is 0 or > PatrolQuotePolicy.MaxPrice || listings.Count == 100 ||
                !listings.TryAdd(row.Id, row))
            {
                invalid = true;
                return;
            }
        }
    }

    public static int DisplayedHits(ReadOnlySpan<byte> caption)
    {
        int count = 0;
        bool inNumber = false;
        bool ended = false;
        foreach (var value in caption)
        {
            if (value is >= (byte)'0' and <= (byte)'9')
            {
                if (ended) return -1;
                inNumber = true;
                count = count * 10 + value - '0';
                if (count > 100) return -1;
            }
            else if (inNumber) ended = true;
        }
        return inNumber ? count : -1;
    }

    // Returns zero for an invalid response, null while incomplete. Every visible native
    // row must be independently observed in the same server response, with the same values.
    public int? Lowest(byte request, uint count, int displayedHits, ReadOnlySpan<QuoteRow> displayed)
    {
        if (invalid || count > 100) return 0;
        if (sequence != request || count == 0 || displayed.Length != count || displayedHits != (int)count ||
            listings.Count != count) return null;
        var minimum = PatrolQuotePolicy.MaxPrice;
        // A duplicate displayed row must not mask a different, cheaper server row.
        Span<ulong> seen = stackalloc ulong[100];
        for (int i = 0; i < displayed.Length; ++i)
        {
            var row = displayed[i];
            if (!listings.TryGetValue(row.Id, out var observed) || observed != row ||
                seen[..i].Contains(row.Id)) return 0;
            seen[i] = row.Id;
            minimum = Math.Min(minimum, (int)row.UnitPrice);
        }
        return minimum;
    }
}
