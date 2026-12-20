using RealmPortal.Contracts;
namespace RealmPortal.Web.Services;

public sealed partial class HttpPortalBackend
{
    public Task<TradePage> GetTradeAsync(PortalActor actor, TradeQuery query, CancellationToken token = default) => Send<TradePage>("v1/trade?realm=" + Uri.EscapeDataString(query.Realm) + "&search=" + Uri.EscapeDataString(query.Search) + "&kind=" + query.Kind + "&scope=" + query.Scope + "&status=" + query.Status + "&sort=" + query.Sort + "&page=" + query.Page + "&pageSize=" + query.PageSize, actor, token: token);
    public Task<TradeAssets> GetTradeAssetsAsync(PortalActor actor, string realm, string character, CancellationToken token = default) => Send<TradeAssets>("v1/trade/assets?realm=" + Uri.EscapeDataString(realm) + "&character=" + Uri.EscapeDataString(character), actor, token: token);
    public Task<TradeDetail> GetTradeDetailAsync(PortalActor actor, string id, CancellationToken token = default) => Send<TradeDetail>("v1/trade/listings/" + Uri.EscapeDataString(id), actor, token: token);
    public Task<TradeDetail> CreateTradeAsync(PortalActor actor, CreateTradeRequest request, CancellationToken token = default) => Send<TradeDetail>("v1/trade/listings", actor, request, token);
    public Task<TradeDetail> BuyTradeAsync(PortalActor actor, BuyTradeRequest request, CancellationToken token = default) => Send<TradeDetail>("v1/trade/purchase", actor, request, token);
    public Task<TradeDetail> ReturnTradeAsync(PortalActor actor, ReturnTradeRequest request, CancellationToken token = default) => Send<TradeDetail>("v1/trade/return", actor, request, token);
    public Task<TradePolicy> GetTradePolicyAsync(PortalActor actor, string realm, CancellationToken token = default) => Send<TradePolicy>("v1/trade/policy?realm=" + Uri.EscapeDataString(realm), actor, token: token);
    public Task<TradePolicy> SaveTradePolicyAsync(PortalActor actor, TradePolicyRequest request, CancellationToken token = default) => Send<TradePolicy>("v1/trade/policy", actor, request, token);
}
