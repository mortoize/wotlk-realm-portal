using System.Globalization;
using RealmPortal.Contracts;
using RealmPortal.Native.Persistence;
using RealmPortal.Native.Trade;
namespace RealmPortal.Native;

public sealed partial class NativeBackend : IPortalTrade
{
    private readonly MySqlTradeStore? tradeStore;
    private readonly ITradeAssetExecutor tradeExecutor = new UnavailableTradeExecutor();
    private MySqlTradeStore TradeStore => tradeStore ?? throw new DemoException("A Trade saját adattára még nincs beállítva.", 503);
    private TradeService Trades => new(TradeStore, tradeExecutor, time);
    private async Task TradeRealm(PortalActor actor, string realm, bool admin, CancellationToken token)
    {
        if (Realm(realm) is null || !(await portalState.Read(token)).Settings.Realms.Any(x => x.Id == realm && x.Enabled)) throw new DemoException("A realm nem elérhető.", 404);
        if (admin && !(await AdminRealms(actor, token)).Any(x => x.Id.ToString(CultureInfo.InvariantCulture) == realm)) throw new DemoException("Ehhez a realmhez nincs adminjog.", 403);
    }
    public async Task<TradePage> GetTradeAsync(PortalActor actor, TradeQuery query, CancellationToken token = default)
    {
        actor = await GetSessionAsync(actor, token); TradeRules.Query(query); await TradeRealm(actor, query.Realm, query.Scope == "admin", token);
        return await TradeStore.BrowseAsync(actor, query, tradeExecutor.Availability, time.GetUtcNow().UtcTicks, token);
    }
    public async Task<TradeAssets> GetTradeAssetsAsync(PortalActor actor, string realm, string character, CancellationToken token = default)
    {
        actor = await GetSessionAsync(actor, token); await TradeRealm(actor, realm, false, token);
        var owned = await Characters(Realm(realm)!, " AND c.account=@account AND c.guid=@guid", "c.guid", 1, p => { p.AddWithValue("@account", actor.AccountId); p.AddWithValue("@guid", character); }, token);
        if (owned.Count == 0) throw new DemoException("A karakter nem található.", 404);
        return new(tradeExecutor.Availability, (await tradeExecutor.PreviewAsync(actor, realm, character, token)).Select(x => x.Asset).ToArray());
    }
    public async Task<TradeDetail> GetTradeDetailAsync(PortalActor actor, string id, CancellationToken token = default)
    {
        actor = await GetSessionAsync(actor, token);
        var realm=await TradeStore.RealmAsync(id,token);await TradeRealm(actor,realm,false,token);
        var gm=actor.IsAdmin&&(await AdminRealms(actor,token)).Any(x=>x.Id.ToString(CultureInfo.InvariantCulture)==realm);
        return await TradeStore.DetailAsync(actor, id, gm, tradeExecutor.Availability, time.GetUtcNow().UtcTicks, token);
    }
    public async Task<TradeDetail> CreateTradeAsync(PortalActor actor, CreateTradeRequest request, CancellationToken token = default)
    { actor = await GetSessionAsync(actor, token); await TradeRealm(actor, request.Realm, false, token); return await Trades.CreateAsync(actor, request, token); }
    public async Task<TradeDetail> BuyTradeAsync(PortalActor actor, BuyTradeRequest request, CancellationToken token = default)
    { actor = await GetSessionAsync(actor, token); var detail = await GetTradeDetailAsync(actor, request.ListingId, token); await TradeRealm(actor, detail.Listing.Realm, false, token); return await Trades.BuyAsync(actor, request, token); }
    public async Task<TradeDetail> ReturnTradeAsync(PortalActor actor, ReturnTradeRequest request, CancellationToken token = default)
    { actor = await GetSessionAsync(actor, token); var detail = await GetTradeDetailAsync(actor, request.ListingId, token); await TradeRealm(actor, detail.Listing.Realm, false, token); var gm=!detail.Listing.Owned&&actor.IsAdmin;if(gm)await TradeRealm(actor,detail.Listing.Realm,true,token);return await Trades.ReturnAsync(actor, request, gm, token); }
    public async Task<TradePolicy> GetTradePolicyAsync(PortalActor actor, string realm, CancellationToken token = default)
    { actor = await GetSessionAsync(actor, token); await TradeRealm(actor, realm, false, token); return await TradeStore.PolicyAsync(realm, token); }
    public async Task<TradePolicy> SaveTradePolicyAsync(PortalActor actor, TradePolicyRequest request, CancellationToken token = default)
    {
        actor = await GetSessionAsync(actor, token); await TradeRealm(actor, request.Policy.Realm, true, token);
        if (!await GlobalAdmin(actor, token)) throw new DemoException("A közös Trade-díj módosításához globális adminjog szükséges.", 403);
        return await TradeStore.SavePolicyAsync(actor, request, token);
    }
    public Task ReconcileTradeAsync(CancellationToken token) => Trades.TickAsync(options.AuthDomainId, token);
}
