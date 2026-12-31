using System.Runtime.InteropServices;
using Dalamud.Game.Network.Structures;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Info;
using FFXIVClientStructs.FFXIV.Component.GUI;
using RetainerRecall;

internal static unsafe class QuoteChecks
{
    private static int clicks, closes, passed;

    [UnmanagedCallersOnly]
    private static void Click(AtkEventListener* self, AtkEventType type, int param, AtkEvent* evt, AtkEventData* input)
    {
        if (type == AtkEventType.ButtonClick && input != null) clicks++;
    }

    [UnmanagedCallersOnly]
    private static byte Close(AtkUnitBase* window, byte fireCallback) { closes++; return 1; }

    [UnmanagedCallersOnly]
    private static int Count(AtkComponentList* list) => list->ListLength;

    private sealed class Host(AddonRetainerSell* sale, AddonItemSearchResult* window, InfoProxyItemSearch* proxy) : IPatrolQuoteHost
    {
        public bool SameStock = true;
        public AtkUnitBase* Addon(string name) => name switch
        {
            "RetainerSell" => (AtkUnitBase*)sale,
            "ItemSearchResult" => (AtkUnitBase*)window,
            _ => null
        };
        public InfoProxyItemSearch* Search => proxy;
        public bool TextVisible(AtkTextNode* node) => node != null && node->NodeFlags.HasFlag(NodeFlags.Visible);
        public bool MatchesEditor(AddonRetainerSell* current, Stock stock, nint address) =>
            SameStock && current == sale && address == (nint)sale && stock.ItemId == 123;
    }

    private static IMarketBoardCurrentOfferings ServerPage(int request)
    {
        var listing = VisitProxy.Create<IMarketBoardItemListing>((method, _) => method.Name switch
        {
            "get_ItemId" => (object)123u,
            "get_ListingId" => 71UL,
            "get_PricePerUnit" => 501u,
            "get_ItemQuantity" => 2u,
            _ => throw new NotSupportedException(method.Name)
        });
        return VisitProxy.Create<IMarketBoardCurrentOfferings>((method, _) => method.Name switch
        {
            "get_RequestId" => request,
            "get_ItemListings" => new[] { listing },
            _ => throw new NotSupportedException(method.Name)
        });
    }

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
        passed++;
        Console.WriteLine("PASS " + message);
    }

    public static void Run()
    {
        IMarketBoard.OfferingsReceivedDelegate? receive = null;
        var market = VisitProxy.Create<IMarketBoard>((method, args) =>
        {
            var handler = (IMarketBoard.OfferingsReceivedDelegate)args![0]!;
            if (method.Name == "add_OfferingsReceived") receive += handler;
            else if (method.Name == "remove_OfferingsReceived") receive -= handler;
            else throw new NotSupportedException(method.Name);
            return null;
        });
        AddonRetainerSell sale = default;
        AddonItemSearchResult window = default;
        InfoProxyItemSearch proxy = default;
        AtkComponentNode node = default;
        AtkComponentButton compare = default;
        AtkEvent click = default;
        AtkTextNode hits = default;
        AtkComponentList results = default;

        var saleVtable = stackalloc nint[3];
        saleVtable[2] = (nint)(delegate* unmanaged<AtkEventListener*, AtkEventType, int, AtkEvent*, AtkEventData*, void>)&Click;
        *(nint*)&sale = (nint)saleVtable;
        var windowVtable = stackalloc nint[5];
        windowVtable[4] = (nint)(delegate* unmanaged<AtkUnitBase*, byte, byte>)&Close;
        *(nint*)&window = (nint)windowVtable;
        var listVtable = stackalloc nint[37];
        listVtable[36] = (nint)(delegate* unmanaged<AtkComponentList*, int>)&Count;
        *(nint*)&results = (nint)listVtable;
        node.NodeFlags = NodeFlags.Enabled | NodeFlags.Visible;
        node.AtkEventManager.Event = &click;
        click.Listener = (AtkEventListener*)&sale;
        click.State.EventType = AtkEventType.ButtonClick;
        compare.OwnerNode = &node;
        sale.ComparePrices = &compare;
        sale.IsVisible = true;
        window.AtkUnitBase.Flags1A1 = 1;
        window.Id = 22;
        window.Results = &results;
        window.HitsMessage = &hits;
        results.ListLength = 1;
        hits.NodeFlags = NodeFlags.Visible;
        var caption = stackalloc byte[6];
        "1 hit"u8.CopyTo(new Span<byte>(caption, 5));
        caption[5] = 0;
        hits.NodeText.StringPtr = caption;
        hits.NodeText.BufUsed = 6;
        proxy.SearchItemId = 123;
        proxy.ListingCount = 1;
        proxy.CurrentRequestId = 40;
        proxy.NextRequestId = 41;
        proxy.Listings[0] = new() { ListingId = 71, ItemId = 123, Quantity = 2, UnitPrice = 501 };
        var host = new Host(&sale, &window, &proxy);
        using var quote = new PatrolQuote(market, host);
        quote.LoadSettings("""{"UndercutPrice":4,"UndercutUsePercent":false,"UndercutPercent":0,"EnablePriceRounding":false,"PriceRoundingMultiple":5}""");
        var source = new Stock(0, 2, 123, 0, 4, 99);
        var dialog = new SaleDialog((nint)(&sale), 4, 1, 4, 999999999);
        quote.Begin(source, dialog);
        Check(clicks == 1 && receive != null, "Begin dispatches one compare event with a fresh server subscription");
        var oldHandler = receive!;
        window.IsVisible = true;
        oldHandler(ServerPage(40));
        Check(quote.Poll(source, dialog) == null && closes == 0, "previous same-item query in the native cache is rejected");
        quote.Reset();
        Check(closes == 1 && receive == null, "timeout/reset releases event handler and closes only the owned comparison");
        window.IsVisible = false;
        quote.Begin(source, dialog);
        window.IsVisible = true;
        proxy.CurrentRequestId = 41;
        proxy.NextRequestId = 42;
        oldHandler(ServerPage(41));
        receive!(ServerPage(40));
        Check(quote.Poll(source, dialog) == null && closes == 1, "detached listener and late earlier request cannot price a retry");
        receive!(ServerPage(41));
        Check(quote.Poll(source, dialog) == null && closes == 2, "one corroborated offer closes comparison before exposing a quote");
        Check(quote.Poll(source, dialog) == null && closes == 2, "closing comparison waits without a second close");
        window.IsVisible = false;
        Check(quote.Poll(source, dialog) == 497 && receive == null, "confirmed closure yields the helper-configured price and unsubscribes");
        node.AtkEventManager.Event = null;
        quote.Begin(source, dialog);
        Check(quote.Poll(source, dialog) == 0 && clicks == 2 && receive == null, "unavailable compare event returns a retryable failed quote");
        node.AtkEventManager.Event = &click;
        quote.Begin(source, dialog);
        window.IsVisible = true;
        host.SameStock = false;
        Check(quote.Poll(source, dialog) == 0, "changed source rejects a pending comparison");
        quote.Reset();
        Check(closes == 2 && receive == null, "reset avoids closing a comparison owned by another source");
        Console.WriteLine($"{passed} quote lifecycle checks passed");
    }
}
