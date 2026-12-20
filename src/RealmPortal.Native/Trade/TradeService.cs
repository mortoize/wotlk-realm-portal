using RealmPortal.Contracts;
using RealmPortal.Native.Persistence;
namespace RealmPortal.Native.Trade;

/// <summary>Orchestration is separate from native effects. A leased, ambiguous dispatch is only inspected.</summary>
public sealed class TradeService(MySqlTradeStore store, ITradeAssetExecutor executor, TimeProvider time)
{
    public async Task<TradeDetail> CreateAsync(PortalActor actor, CreateTradeRequest request, CancellationToken token)
    {
        if (await store.RequestAsync(actor, request.RequestId, request, token) is {} prior) return await Detail(actor, prior.ListingId, token);
        Enabled(null);
        var candidates = await executor.PreviewAsync(actor, request.Realm, request.CharacterId, token);
        var candidate = candidates.SingleOrDefault(x => x.Asset.Reference == request.Asset) ?? throw new DemoException("A jószág nem található.", 404);
        Enabled(candidate.Asset.Kind);
        if(request.Quantity is not null)
        {
            var quantity=TradeRules.Amount(request.Quantity,true);
            if(candidate.Asset.Kind!="gold"||quantity>TradeRules.Amount(candidate.Asset.Quantity))throw new DemoException("Érvénytelen Trade-mennyiség.");
            candidate=candidate with{Asset=candidate.Asset with{Quantity=quantity.ToString(System.Globalization.CultureInfo.InvariantCulture)}};
        }
        var op = await store.CreateAsync(actor, request, candidate, time.GetUtcNow().UtcTicks, token); await DriveAsync(op.Id, token); return await Detail(actor, op.ListingId, token);
    }
    public async Task<TradeDetail> BuyAsync(PortalActor actor, BuyTradeRequest request, CancellationToken token)
    {
        if (await store.RequestAsync(actor, request.RequestId, request, token) is {} prior) return await Detail(actor, prior.ListingId, token);
        var detail = await Detail(actor, request.ListingId, token); Enabled(detail.Listing.Kind);
        await executor.ValidateReceiverAsync(actor, detail.Listing.Realm, detail.Listing.Kind, request.CharacterId, token);
        var op = await store.BuyAsync(actor, request, time.GetUtcNow().UtcTicks, token); await DriveAsync(op.Id, token); return await Detail(actor, op.ListingId, token);
    }
    public async Task<TradeDetail> ReturnAsync(PortalActor actor, ReturnTradeRequest request, bool admin, CancellationToken token)
    {
        if (await store.RequestAsync(actor, request.RequestId, request, token) is {} prior) return await store.DetailAsync(actor, prior.ListingId, admin, executor.Availability, time.GetUtcNow().UtcTicks, token);
        var detail = await store.DetailAsync(actor, request.ListingId, admin, executor.Availability, time.GetUtcNow().UtcTicks, token); Enabled(detail.Listing.Kind);
        var op = await store.ReturnAsync(actor, request, admin, time.GetUtcNow().UtcTicks, token); await DriveAsync(op.Id, token);
        return await store.DetailAsync(actor, op.ListingId, admin, executor.Availability, time.GetUtcNow().UtcTicks, token);
    }
    private Task<TradeDetail> Detail(PortalActor actor, string id, CancellationToken token) => store.DetailAsync(actor, id, false, executor.Availability, time.GetUtcNow().UtcTicks, token);
    private void Enabled(string? kind)
    {
        var a = executor.Availability;
        if (kind switch { "item" => !a.Items, "gold" => !a.Gold, "character" => !a.Characters, _ => !a.Items && !a.Gold && !a.Characters }) throw new DemoException(a.Message, 409);
    }
    public async Task DriveAsync(string id, CancellationToken token)
    {
        var claimed = await store.ClaimAsync(id, time.GetUtcNow().UtcTicks, token); if (claimed is null) return;
        var (execution, lease, dispatch) = claimed.Value; TradeOutcome result;
        try { result = dispatch ? await executor.ExecuteAsync(execution, token) : await executor.InspectAsync(execution, token); }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or DemoException or InvalidDataException or System.Text.Json.JsonException or MySqlConnector.MySqlException)
        { result = new("unknown", "Az átadás eredménye ellenőrzést igényel. A letét és a SHARD-foglalás megmaradt."); }
        await store.ApplyAsync(id, lease, result, time.GetUtcNow().UtcTicks, CancellationToken.None);
    }
    public async Task TickAsync(string domain, CancellationToken token)
    {
        foreach (var request in await store.ExpiredAsync(time.GetUtcNow().UtcTicks, token))
        {
            var seller = await store.SellerAsync(request.ListingId, domain, token);
            try { await ReturnAsync(seller.Actor, request, false, token); }
            catch (DemoException e) when (e.StatusCode == 409) { }
        }
        foreach (var id in await store.PendingAsync(time.GetUtcNow().UtcTicks, token)) await DriveAsync(id, token);
    }
}
