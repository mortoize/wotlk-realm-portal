using System.Globalization;
using System.Numerics;

namespace RealmPortal.Contracts;

public sealed record TradeQuery(string Realm, string Search = "", string Kind = "all", string Scope = "market", string Status = "all", string Sort = "newest", int Page = 1, int PageSize = 20);
public sealed record TradeAvailability(bool Synthetic, bool Items, bool Gold, bool Characters, string Message);
public sealed record TradePolicy(string Realm, bool Items = true, bool Gold = true, bool Characters = true, string Fee = "0", int ListingHours = 48, int Revision = 1);
public sealed record TradeAsset(string Reference, string CharacterId, string Kind, string Name, string Quantity, string Revision, bool Eligible, string Reason, bool Online = false, string? ItemId = null, int Quality = 0, string[]? Details = null);
public sealed record TradeAssets(TradeAvailability Availability, TradeAsset[] Rows);
public sealed record TradeListing(string Id, string Realm, string Kind, string Name, string Seller, string Quantity, string Price, string Fee, string Status, int Revision, DateTimeOffset ExpiresAt, bool Owned, bool Purchased, string? ItemId = null);
public sealed record TradePage(TradeListing[] Rows, int Total, int Page, int PageSize, int Pages, TradeAvailability Availability);
public sealed record TradeDetail(TradeListing Listing, string[] Details, string SourceCharacter, string? ReceiverCharacter, string Message, bool CanBuy, bool CanReturn);
public sealed record CreateTradeRequest(string RequestId, string Realm, string CharacterId, string Asset, string AssetRevision, string Price, int PolicyRevision, string? Quantity = null);
public sealed record BuyTradeRequest(string RequestId, string ListingId, int Revision, string? CharacterId);
public sealed record ReturnTradeRequest(string RequestId, string ListingId, int Revision);
public sealed record TradePolicyRequest(TradePolicy Policy, int ExpectedRevision);

public interface IPortalTrade
{
    Task<TradePage> GetTradeAsync(PortalActor actor, TradeQuery query, CancellationToken token = default);
    Task<TradeAssets> GetTradeAssetsAsync(PortalActor actor, string realm, string character, CancellationToken token = default);
    Task<TradeDetail> GetTradeDetailAsync(PortalActor actor, string id, CancellationToken token = default);
    Task<TradeDetail> CreateTradeAsync(PortalActor actor, CreateTradeRequest request, CancellationToken token = default);
    Task<TradeDetail> BuyTradeAsync(PortalActor actor, BuyTradeRequest request, CancellationToken token = default);
    Task<TradeDetail> ReturnTradeAsync(PortalActor actor, ReturnTradeRequest request, CancellationToken token = default);
    Task<TradePolicy> GetTradePolicyAsync(PortalActor actor, string realm, CancellationToken token = default);
    Task<TradePolicy> SaveTradePolicyAsync(PortalActor actor, TradePolicyRequest request, CancellationToken token = default);
}

public static class TradeRules
{
    public static bool Kind(string value) => value is "item" or "gold" or "character";
    public static BigInteger Amount(string value, bool positive = false)
    {
        if (value is null || value.Length is < 1 or > 50 || value.Any(c => c is < '0' or > '9') || !BigInteger.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var n) || positive && n <= 0)
            throw new DemoException("Érvénytelen Trade-mennyiség.");
        return n;
    }
    public static string Sum(string first, string second) => (Amount(first) + Amount(second)).ToString(CultureInfo.InvariantCulture);
    public static void Query(TradeQuery q)
    {
        if (q.Realm is null || q.Realm.Length is < 1 or > 32 || q.Search is null || q.Search.Length > 80 || q.Page is < 1 or > 10000 || q.PageSize is not (10 or 20 or 50) || q.Kind != "all" && !Kind(q.Kind) || q.Scope is not ("market" or "mine" or "purchases" or "admin") || q.Sort is not ("newest" or "name" or "price-asc" or "price-desc") || q.Status is not ("all" or "reserving" or "active" or "sale-pending" or "sold" or "return-pending" or "returned" or "rejected"))
            throw new DemoException("Érvénytelen Trade-szűrés.");
    }
    public static void Request(string id)
    {
        if (id is null || id.Length is < 1 or > 100 || id.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_')))
            throw new DemoException("Érvénytelen kérésazonosító.");
    }
    public static void Policy(TradePolicy p)
    {
        if (p.ListingHours is not (24 or 48 or 72) || p.Realm is null || p.Realm.Length is < 1 or > 32) throw new DemoException("Érvénytelen Trade-beállítás.");
        Amount(p.Fee);
    }
    public static void Asset(TradeAsset asset, string expectedRevision)
    {
        if (!Kind(asset.Kind) || !asset.Eligible || asset.Online || asset.Revision != expectedRevision || asset.Kind == "item" && asset.Quality != 4)
            throw new DemoException("A jószág állapota megváltozott, vagy nem adható el. Frissítsd a listát.", 409);
        Amount(asset.Quantity, true);
    }
    public static bool Enabled(TradePolicy policy, string kind) => kind switch { "item" => policy.Items, "gold" => policy.Gold, "character" => policy.Characters, _ => false };
    public static readonly TradeAvailability NativeUnavailable = new(false, false, false, false, "A Trade átadásának szerveroldali ellenőrzése még nem teljes. A piactér megtekinthető; új hirdetés és vásárlás egyelőre nem indítható.");
    public static readonly TradeAvailability DummyAvailable = new(true, true, true, true, "Dummy piactér: a műveletek mintaadatokat módosítanak.");
}
