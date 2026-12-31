using Dalamud.Game.Network.Structures;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Info;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace RetainerRecall;

internal unsafe interface IPatrolQuoteHost
{
    AtkUnitBase* Addon(string name);
    InfoProxyItemSearch* Search { get; }
    bool MatchesEditor(AddonRetainerSell* sale, Stock source, nint address);
    bool TextVisible(AtkTextNode* node);
}

internal sealed unsafe class PatrolQuote(IMarketBoard market, IPatrolQuoteHost host) : IPatrolQuote, IDisposable
{
    public PatrolQuote(IMarketBoard market, IGameGui gui) : this(market, new GameHost(gui)) { }
    private PatrolQuotePolicy? policy;
    private Stock? stock;
    private nint editor;
    private nint result;
    private ushort resultId;
    private byte previousNext;
    private byte? priorListingRequest;
    private int? closingPrice;
    private IMarketBoard.OfferingsReceivedDelegate? handler;
    private Observation? observation;

    public void LoadSettings(string json)
    {
        policy = null;
        policy = PatrolQuotePolicy.Read(json);
    }

    public void Begin(Stock source, SaleDialog dialog)
    {
        Reset();
        var sale = (AddonRetainerSell*)host.Addon("RetainerSell");
        var proxy = host.Search;
        if (policy == null || proxy == null || !host.MatchesEditor(sale, source, dialog.Address) ||
            !sale->IsVisible || Visible("ItemSearchResult") || Visible("ItemSearch") || Visible("ItemHistory") ||
            sale->ComparePrices == null || sale->ComparePrices->OwnerNode == null || !sale->ComparePrices->IsEnabled) return;

        stock = source;
        editor = dialog.Address;
        previousNext = proxy->NextRequestId;
        priorListingRequest = proxy->SearchItemId == source.ItemId && proxy->ListingCount > 0 ? proxy->CurrentRequestId : null;
        // A delegate already in flight after unsubscription can only write to its old observation.
        observation = new(source.ItemId);
        handler = observation.Receive;
        market.OfferingsReceived += handler;
        try { NativeButton.Click((AtkUnitBase*)sale, sale->ComparePrices); }
        catch (LocalizedException)
        {
            // The compare button was disabled or had no registered click. No sale was submitted.
            Reset();
            return;
        }
        CaptureWindow();
    }

    public int? Poll(Stock source, SaleDialog dialog)
    {
        if (observation == null || stock != source || editor != dialog.Address || policy == null ||
            Visible("ItemSearch") || Visible("ItemHistory")) return 0;
        var sale = (AddonRetainerSell*)host.Addon("RetainerSell");
        if (!host.MatchesEditor(sale, source, editor)) return 0;
        var window = (AddonItemSearchResult*)host.Addon("ItemSearchResult");
        if (closingPrice is { } price)
        {
            if (window != null && window->IsVisible) return (nint)window == result && window->Id == resultId ? null : 0;
            if (!sale->IsVisible) return null;
            Reset();
            return price;
        }

        if (window == null || !window->IsVisible) return result == 0 ? null : 0;
        if (!window->IsReady) return null;
        var proxy = host.Search;
        if (proxy == null || proxy->SearchItemId != source.ItemId) return null;
        CaptureWindow();
        if ((nint)window != result || window->Id != resultId) return 0;
        // An unsuccessful/no-listings request may leave NextRequestId unchanged.
        // Do not consume the previous search's cache, even for the exact same item.
        if (host.TextVisible(window->ErrorMessage) && !host.TextVisible(window->HitsMessage)) return 0;
        if (proxy->NextRequestId == previousNext || proxy->CurrentRequestId == priorListingRequest) return null;
        if (proxy->ListingCount > 100) return 0;
        if (window->Results == null || window->Results->IsUpdatePending || window->Results->IsScrollRefreshPending ||
            window->Results->GetItemCount() != proxy->ListingCount ||
            !host.TextVisible(window->HitsMessage)) return null;
        // Addon#1958 renders the server result count in a localized caption with one integer.
        // WaitingForListings can remain set even after the client has fully rendered every offer.
        int hits = PatrolQuotePages.DisplayedHits(window->HitsMessage->NodeText.AsSpan());

        var count = (int)proxy->ListingCount;
        Span<QuoteRow> visible = stackalloc QuoteRow[count];
        for (int i = 0; i < count; ++i)
        {
            ref var row = ref proxy->Listings[i];
            visible[i] = new(row.ListingId, row.ItemId, row.UnitPrice, row.Quantity);
        }
        var lowest = observation.Lowest(proxy->CurrentRequestId, proxy->ListingCount, hits, visible);
        if (lowest is null or 0) return lowest;
        closingPrice = policy.Apply(lowest.Value);
        // Wait for actual comparison closure before handing a quote to the transaction runner.
        if (!window->Close(true)) { closingPrice = null; return 0; }
        return null;
    }

    private void CaptureWindow()
    {
        if (result != 0 || stock == null || Visible("ItemSearch") || Visible("ItemHistory")) return;
        var window = (AddonItemSearchResult*)host.Addon("ItemSearchResult");
        var proxy = host.Search;
        if (window == null || !window->IsVisible || !window->IsReady || proxy == null || proxy->SearchItemId != stock.ItemId) return;
        result = (nint)window;
        resultId = window->Id;
    }

    private bool Visible(string name)
    {
        var addon = host.Addon(name);
        return addon != null && addon->IsVisible;
    }

    private sealed class GameHost(IGameGui gui) : IPatrolQuoteHost
    {
        public AtkUnitBase* Addon(string name) => gui.GetAddonByName<AtkUnitBase>(name);
        public InfoProxyItemSearch* Search => InfoProxyItemSearch.Instance();
        public bool TextVisible(AtkTextNode* node) => node != null && node->AtkResNode.IsVisible();
        public bool MatchesEditor(AddonRetainerSell* sale, Stock source, nint address)
        {
            if (sale == null || (nint)sale != address || !sale->IsReady) return false;
            var agent = RetainerAgentState.Instance();
            if (agent == null || agent->RetainerSellAddonId != sale->Id ||
                (int)agent->SellItemInventoryType != source.Inventory || agent->SellItemInventorySlot != source.Slot) return false;
            var inventory = InventoryManager.Instance();
            var bag = inventory == null ? null : inventory->GetInventoryContainer(agent->SellItemInventoryType);
            if (bag == null || !bag->IsLoaded || bag->Items == null || source.Slot < 0 || source.Slot >= bag->Size) return false;
            var selected = bag->GetInventorySlot(source.Slot);
            return selected != null && !selected->IsSymbolic && selected->ItemId == source.ItemId &&
                   selected->Slot == source.Slot && (byte)selected->Flags == source.Flags && selected->Quantity == source.Quantity;
        }
    }

    public void Reset()
    {
        if (handler != null) market.OfferingsReceived -= handler;
        handler = null;
        observation = null;
        if (stock != null && host.MatchesEditor((AddonRetainerSell*)host.Addon("RetainerSell"), stock, editor))
        {
            CaptureWindow();
            var window = (AddonItemSearchResult*)host.Addon("ItemSearchResult");
            var proxy = host.Search;
            if (closingPrice == null && window != null && (nint)window == result && window->Id == resultId &&
                window->IsVisible && proxy != null && proxy->SearchItemId == stock.ItemId) window->Close(true);
        }
        stock = null;
        editor = result = 0;
        resultId = 0;
        closingPrice = null;
    }

    public void Dispose() => Reset();

    private sealed class Observation(uint item)
    {
        private readonly object gate = new();
        private readonly Dictionary<int, PatrolQuotePages> requests = [];

        public void Receive(IMarketBoardCurrentOfferings offerings)
        {
            // The host reports one event per page. Only a currently displayed generation
            // can be selected in Poll, so late pages for a previous request stay isolated.
            var batch = offerings.ItemListings;
            if (batch.Count == 0 || batch[0].ItemId != item) return;
            Span<QuoteRow> rows = stackalloc QuoteRow[Math.Min(batch.Count, 11)];
            for (int i = 0; i < rows.Length; ++i)
            {
                var row = batch[i];
                rows[i] = new(row.ListingId, row.ItemId, row.PricePerUnit, row.ItemQuantity);
            }
            lock (gate)
            {
                if (!requests.TryGetValue(offerings.RequestId, out var pages))
                {
                    if (requests.Count >= 3) return;
                    requests.Add(offerings.RequestId, pages = new(item));
                }
                pages.Add(offerings.RequestId, rows);
            }
        }

        public int? Lowest(byte request, uint count, int displayedHits, ReadOnlySpan<QuoteRow> displayed)
        {
            lock (gate)
                return requests.TryGetValue(request, out var pages) ? pages.Lowest(request, count, displayedHits, displayed) : null;
        }
    }
}
