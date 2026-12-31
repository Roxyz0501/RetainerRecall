using RetainerRecall;

internal static class PatrolQuoteTests
{
    public static void Run(Action<bool,string> check)
    {
        const string json = """{"UndercutPrice":5,"UndercutUsePercent":false,"UndercutPercent":15,"EnablePriceRounding":false,"PriceRoundingMultiple":10}""";
        var policy = PatrolQuotePolicy.Read(json);
        check(policy.Apply(1234) == 1229, "fresh quote uses saved fixed-gil undercut");
        check((policy with { UsePercent = true }).Apply(1234) == 1048, "percentage truncates fractional gil");
        check((policy with { UsePercent = true, Percent = 0 }).Apply(16_777_217) == 16_777_216,
            "percentage reproduces Marketbuddy single-precision rounding");
        check((policy with { Round = true, Gil = 0 }).Apply(1200) == 1190, "rounding a matching price chooses the preceding multiple");
        check((policy with { Round = true }).Apply(1234) == 1220, "undercut precedes rounding");
        check((policy with { Round = true, Gil = int.MaxValue }).Apply(12) == 1, "huge undercut respects game minimum");
        foreach (var damaged in new[] { "{}", json.Replace("false", "null"), json.Replace(":15", ":199"), json.Replace(":10", ":0") })
        {
            bool rejected = false;
            try { PatrolQuotePolicy.Read(damaged); } catch { rejected = true; }
            check(rejected, "malformed or incomplete pricing policy is not substituted");
        }

        const uint item = 123;
        var rows = Enumerable.Range(1, 13).Select(i => new QuoteRow((ulong)i, item, (uint)(1400 - 100 * i), 8)).ToArray();
        var pages = new PatrolQuotePages(item);
        pages.Add(42, rows.AsSpan(0, 10));
        check(PatrolQuotePages.DisplayedHits("1 hit"u8) == 1 && PatrolQuotePages.DisplayedHits("検索結果　100"u8) == 100 &&
            PatrolQuotePages.DisplayedHits("10 résultats"u8) == 10, "localized hit-count captions accept precise totals");
        check(PatrolQuotePages.DisplayedHits("0–10 of 22"u8) == -1 && PatrolQuotePages.DisplayedHits("loading"u8) == -1,
            "incomplete or ambiguous count caption cannot qualify a quote");
        check(pages.Lowest(42, 13, 13, rows) == null, "missing server page cannot qualify a native quote");
        check(pages.Lowest(42, 10, 13, rows.AsSpan(0, 10)) == null, "ten intermediate rows keep waiting for further pages");
        check(pages.Lowest(42, 10, 10, rows.AsSpan(0, 10)) == 400, "complete ten-row quote uses rendered hit count even with a stale pending flag");
        pages.Add(42, rows.AsSpan(10));
        check(pages.Lowest(42, 13, 13, rows) == 100, "final short page corroborates complete display with pending flag still set");
        check(pages.Lowest(43, 13, 13, rows) == null, "foreign or stale request sequence cannot supply a price");
        check(pages.Lowest(42, 13, 13, rows.AsSpan(1)) == null, "UI rendering a partial result cannot supply a price");
        var changed = rows.ToArray();
        changed[0] = changed[1];
        check(pages.Lowest(42, 13, 13, changed) == 0, "repeat in native rows cannot conceal a cheaper listing");
        changed[0] = rows[0] with { Quantity = 9 };
        check(pages.Lowest(42, 13, 13, changed) == 0, "mismatched server and displayed rows invalidate a price");
        foreach (var bad in new[] { rows[0] with { Id = 0 }, rows[0] with { UnitPrice = 0 }, rows[0] with { Item = 4 }, rows[0] with { Quantity = 0 } })
        {
            var corrupt = new PatrolQuotePages(item);
            corrupt.Add(42, [rows[1], bad]);
            check(corrupt.Lowest(42, 2, 2, [rows[1], bad]) == 0, "bad row invalidates entire response");
        }
        var duplicate = new PatrolQuotePages(item);
        duplicate.Add(42, rows.AsSpan(0, 10));
        duplicate.Add(42, rows.AsSpan(0, 3));
        check(duplicate.Lowest(42, 10, 10, rows.AsSpan(0, 10)) == 0, "overlapping server pages are rejected");
        var single = new PatrolQuotePages(item);
        single.Add(0, [rows[0]]);
        check(single.Lowest(0, 1, 1, rows.AsSpan(0, 1)) == 1300, "a single offer and a wrapped request ID produce a valid quote");
    }
}
