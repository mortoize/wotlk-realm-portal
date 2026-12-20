using System.Data;
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RealmPortal.Contracts;
using RealmPortal.Native.Trade;

namespace RealmPortal.Native.Persistence;

public sealed partial class MySqlTradeStore(PortalDataOptions options)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private PortalDbContext Context() => new(new DbContextOptionsBuilder<PortalDbContext>().UseMySql(options.ConnectionString, new MySqlServerVersion(Version.Parse(options.ServerVersion))).Options);
    private static string Key(PortalActor actor) => MySqlServiceOrders.ActorKey(actor);
    private static async Task<PortalConfigurationRow> Root(PortalDbContext db, CancellationToken token) => (await db.Configurations.FromSqlRaw("SELECT * FROM portal_configuration WHERE Id=1 FOR UPDATE").ToListAsync(token)).Single();
    private static string Payload<T>(T value) => JsonSerializer.Serialize(value, Json);
    private static TradeCandidate Candidate(PortalTradeEscrowRow row) => new(JsonSerializer.Deserialize<TradeAsset>(row.SnapshotJson, Json) ?? throw new InvalidDataException("Missing Trade snapshot."), row.NativePayload);
    private static TradeListing Project(PortalTradeListingRow row, string actor) => new(row.Id, row.RealmId, row.Kind, row.Name, row.SellerName, row.Quantity, row.Price, row.Fee, row.Status, row.Revision, new(row.ExpiresTicks, TimeSpan.Zero), row.SellerKey == actor, row.BuyerKey == actor, row.ItemId);
    private static bool Visible(PortalTradeListingRow row, string actor, bool admin, long now) => admin || row.SellerKey == actor || row.BuyerKey == actor || row.Status == "active" && row.ExpiresTicks > now;
    public async Task<string> RealmAsync(string id,CancellationToken token)
    {await using var db=Context();return await db.TradeListings.Where(x=>x.Id==id).Select(x=>x.RealmId).SingleOrDefaultAsync(token)??throw new DemoException("A hirdetés nem található.",404);}

    public async Task<TradePolicy> PolicyAsync(string realm, CancellationToken token)
    {
        await using var db = Context(); var root = await db.Configurations.AsNoTracking().SingleAsync(x => x.Id == 1, token);
        var row = await db.TradePolicies.AsNoTracking().SingleOrDefaultAsync(x => x.RealmId == realm, token);
        return new(realm, row?.Items ?? true, row?.Gold ?? true, row?.Characters ?? true, root.TradeFee, root.ListingHours, root.Revision);
    }
    public async Task<TradePolicy> SavePolicyAsync(PortalActor actor, TradePolicyRequest request, CancellationToken token)
    {
        TradeRules.Policy(request.Policy);
        if(!actor.IsAdmin)throw new DemoException("Adminjog szükséges.",403);
        await using var db = Context(); await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token); var root = await Root(db, token);
        if (root.Revision != request.ExpectedRevision) throw new DemoException("A beállítás megváltozott. Frissítsd az oldalt.", 409);
        var row = await db.TradePolicies.SingleOrDefaultAsync(x => x.RealmId == request.Policy.Realm, token);
        if (row is null) { row = new() { RealmId = request.Policy.Realm }; db.TradePolicies.Add(row); }
        row.Items = request.Policy.Items; row.Gold = request.Policy.Gold; row.Characters = request.Policy.Characters; row.Revision++;
        root.TradeFee = TradeRules.Amount(request.Policy.Fee).ToString(CultureInfo.InvariantCulture); root.ListingHours = request.Policy.ListingHours; root.Revision++; root.Version++;
        var id=Guid.NewGuid().ToString("N");var now=DateTimeOffset.UtcNow.UtcTicks;
        db.Receipts.Add(new(){Id="trade-policy:"+id,ActorId=actor.AccountId,RequestId="trade-policy-"+id,Hash=id,RealmId=request.Policy.Realm,Action="Trade:policy",Status="completed",Message="A Trade beállításai mentve.",AtTicks=now,ContextJson=Payload(request.Policy)});
        db.Audit.Add(new(){RealmId=request.Policy.Realm,Actor=actor.Name,Action="Trade:policy",Result="A Trade beállításai mentve.",AtTicks=now});
        await db.SaveChangesAsync(token); await tx.CommitAsync(token); return request.Policy with { Revision = root.Revision };
    }
    public async Task<TradePage> BrowseAsync(PortalActor actor, TradeQuery query, TradeAvailability availability, long now, CancellationToken token)
    {
        TradeRules.Query(query); var actorKey = Key(actor);
        await using var db = Context(); await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, token);
        var domain=actor.AuthDomainId+":";
        var rows = db.TradeListings.AsNoTracking().Where(x => x.RealmId == query.Realm && x.SellerKey.StartsWith(domain));
        rows = query.Scope switch { "mine" => rows.Where(x => x.SellerKey == actorKey), "purchases" => rows.Where(x => x.BuyerKey == actorKey), "admin" => rows, _ => rows.Where(x => x.Status == "active" && x.ExpiresTicks > now) };
        if (query.Kind != "all") rows = rows.Where(x => x.Kind == query.Kind);
        if (query.Status != "all") rows = rows.Where(x => x.Status == query.Status);
        var search = query.Search.Trim().ToLowerInvariant(); if (search.Length > 0) rows = rows.Where(x => x.Name.ToLower().Contains(search) || x.SellerName.ToLower().Contains(search) || x.Id == search);
        var total = await rows.CountAsync(token); var pages = Math.Max(1, (total + query.PageSize - 1) / query.PageSize); var page = Math.Min(query.Page, pages);
        var sorted = query.Sort switch { "name" => rows.OrderBy(x => x.Name).ThenBy(x => x.Id), "price-asc" => rows.OrderBy(x => x.PriceSort).ThenBy(x => x.Id), "price-desc" => rows.OrderByDescending(x => x.PriceSort).ThenBy(x => x.Id), _ => rows.OrderByDescending(x => x.CreatedTicks).ThenBy(x => x.Id) };
        var result = await sorted.Skip((page - 1) * query.PageSize).Take(query.PageSize).ToArrayAsync(token); await tx.CommitAsync(token);
        return new(result.Select(x => Project(x, actorKey)).ToArray(), total, page, query.PageSize, pages, availability);
    }
    public async Task<TradeDetail> DetailAsync(PortalActor actor, string id, bool admin, TradeAvailability availability, long now, CancellationToken token)
    {
        await using var db = Context(); var row = await db.TradeListings.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, token);
        if (row is null || !row.SellerKey.StartsWith(actor.AuthDomainId+":",StringComparison.Ordinal) || !Visible(row, Key(actor), admin, now)) throw new DemoException("A hirdetés nem található.", 404);
        var escrow = await db.TradeEscrows.AsNoTracking().SingleAsync(x => x.Id == id, token); var enabled = row.Kind switch { "item" => availability.Items, "gold" => availability.Gold, _ => availability.Characters };
        var policy=await db.TradePolicies.AsNoTracking().SingleOrDefaultAsync(x=>x.RealmId==row.RealmId,token);
        var canBuy=TradeRules.Enabled(new(row.RealmId,policy?.Items??true,policy?.Gold??true,policy?.Characters??true),row.Kind);
        return new(Project(row, Key(actor)), Candidate(escrow).Asset.Details ?? [], row.SourceCharacter, row.BuyerKey == Key(actor) || row.SellerKey == Key(actor) || admin ? row.ReceiverCharacter : null, row.Message,
            enabled && canBuy && row.Status == "active" && row.ExpiresTicks > now && row.SellerKey != Key(actor), enabled && (row.SellerKey == Key(actor) || admin) && row.Status == "active");
    }
    public async Task<PortalTradeOperationRow?> RequestAsync(PortalActor actor, string requestId, object request, CancellationToken token)
    {
        TradeRules.Request(requestId); await using var db = Context(); var key = Key(actor);
        var prior = await db.TradeOperations.AsNoTracking().SingleOrDefaultAsync(x => x.ActorKey == key && x.RequestId == requestId, token);
        if (prior is not null && prior.RequestJson != Payload(request)) throw new DemoException("Azonos kérésazonosítóhoz eltérő tartalom tartozik.", 409);
        return prior;
    }
    private static async Task<PortalTradeOperationRow?> Existing(PortalDbContext db, PortalActor actor, string requestId, object request, CancellationToken token)
    {
        var key = Key(actor); var row = await db.TradeOperations.SingleOrDefaultAsync(x => x.ActorKey == key && x.RequestId == requestId, token);
        if (row is not null && row.RequestJson != Payload(request)) throw new DemoException("Azonos kérésazonosítóhoz eltérő tartalom tartozik.", 409);
        return row;
    }
    private static PortalTradeOperationRow Operation(PortalActor actor, string requestId, object request, string listingId, string action, long now) => new()
    { Id = Guid.NewGuid().ToString("N"), ListingId = listingId, ActorKey = Key(actor), ActorId = actor.AccountId, ActorName = actor.Name, RequestId = requestId, RequestJson = Payload(request), Action = action, UpdatedTicks = now };

    public async Task<PortalTradeOperationRow> CreateAsync(PortalActor actor, CreateTradeRequest request, TradeCandidate candidate, long now, CancellationToken token)
    {
        TradeRules.Request(request.RequestId); TradeRules.Asset(candidate.Asset, request.AssetRevision); var price = TradeRules.Amount(request.Price, true).ToString(CultureInfo.InvariantCulture);
        if (candidate.Asset.Reference != request.Asset || candidate.Asset.CharacterId != request.CharacterId) throw new DemoException("Érvénytelen jószág.", 409);
        await using var db = Context(); await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token); var root = await Root(db, token);
        if (await Existing(db, actor, request.RequestId, request, token) is {} prior) return prior;
        var policy = await db.TradePolicies.SingleOrDefaultAsync(x => x.RealmId == request.Realm, token);
        if (root.Revision != request.PolicyRevision || !TradeRules.Enabled(new(request.Realm, policy?.Items ?? true, policy?.Gold ?? true, policy?.Characters ?? true), candidate.Asset.Kind)) throw new DemoException("A Trade beállítása megváltozott. Frissítsd az oldalt.", 409);
        var payable=TradeRules.Sum(price,root.TradeFee);TradeRules.Amount(payable);
        var assetKey = actor.AuthDomainId + ":" + request.Realm + ":" + request.CharacterId + ":" + request.Asset;
        if (assetKey.Length > 200 || await db.TradeListings.AnyAsync(x => x.ActiveAssetKey == assetKey, token)) throw new DemoException("A jószág már letétben van.", 409);
        if (await db.TradeListings.CountAsync(x => x.SellerKey == Key(actor) && x.ActiveAssetKey != null, token) >= 100) throw new DemoException("Elérted a függő hirdetések korlátját.", 409);
        var row = new PortalTradeListingRow { Id = Guid.NewGuid().ToString("N"), RealmId = request.Realm, Kind = candidate.Asset.Kind, Name = candidate.Asset.Name, SellerKey = Key(actor), SellerId = actor.AccountId, SellerName = actor.Name, SourceCharacter = request.CharacterId, Quantity = candidate.Asset.Quantity, Price = price, PriceSort = payable.PadLeft(50, '0'), Fee = root.TradeFee, ItemId = candidate.Asset.ItemId, ActiveAssetKey = assetKey, CreatedTicks = now, ExpiresTicks = now + TimeSpan.FromHours(root.ListingHours).Ticks, Message = "A jószág letétbe helyezése folyamatban van." };
        var operation = Operation(actor, request.RequestId, request, row.Id, "reserve", now);
        db.TradeListings.Add(row); db.TradeEscrows.Add(new() { Id = row.Id, SnapshotJson = Payload(candidate.Asset), NativePayload = candidate.NativePayload }); db.TradeOperations.Add(operation);
        await Audit(db, row, operation, now, token); root.Version++; await db.SaveChangesAsync(token); await tx.CommitAsync(token); return operation;
    }
    public async Task<PortalTradeOperationRow> BuyAsync(PortalActor actor, BuyTradeRequest request, long now, CancellationToken token)
    {
        TradeRules.Request(request.RequestId);
        await using var db = Context(); await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token); var root = await Root(db, token);
        if (await Existing(db, actor, request.RequestId, request, token) is {} prior) return prior;
        var row = await db.TradeListings.SingleOrDefaultAsync(x => x.Id == request.ListingId, token) ?? throw new DemoException("A hirdetés nem található.", 404);
        if (row.SellerKey == Key(actor) || row.Status != "active" || row.Revision != request.Revision || row.ExpiresTicks <= now) throw new DemoException("A hirdetés már nem vásárolható meg.", 409);
        var policy = await db.TradePolicies.SingleOrDefaultAsync(x => x.RealmId == row.RealmId, token);
        if (!TradeRules.Enabled(new(row.RealmId, policy?.Items ?? true, policy?.Gold ?? true, policy?.Characters ?? true), row.Kind)) throw new DemoException("Ez a Trade-kategória jelenleg nem vásárolható meg.", 409);
        var wallet = await Wallet(db, Key(actor), token); var held = (await db.ServiceOrders.Where(x => x.ActorKey == Key(actor) && x.ActiveTargetKey != null).Select(x => x.Price).ToArrayAsync(token)).Aggregate(BigInteger.Zero, (sum, p) => sum + TradeRules.Amount(p));
        var total = TradeRules.Sum(row.Price, row.Fee); if (wallet.NeedsReview || System.Numerics.BigInteger.Parse(ServicePricing.Amount(wallet.Total),CultureInfo.InvariantCulture) - held < TradeRules.Amount(total)) throw new DemoException("Nincs elegendő elérhető SHARD.", 409);
        var op = Operation(actor, request.RequestId, request, row.Id, "deliver", now);
        row.BuyerKey = Key(actor); row.BuyerId = actor.AccountId; row.ReceiverCharacter = request.CharacterId; row.OrderId = op.Id; row.Status = "sale-pending"; row.Revision++; row.Message = "A SHARD-foglalás elkészült; az átadás folyamatban van.";
        db.TradeOperations.Add(op);
        db.ServiceOrders.Add(new() { Id = op.Id, ActorKey = Key(actor), ActorId = actor.AccountId, ActorName = actor.Name, RequestId = "trade-" + op.Id, RequestHash = op.Id, QuoteId = op.Id, RealmId = row.RealmId, Kind = "trade", CharacterId = request.CharacterId, Target = row.Name, DisplayName = "Trade · " + row.Name, Price = total, Status = "dispatching", ActiveTargetKey = "trade:" + row.Id, NativeRequestId = op.Id, Message = row.Message, CreatedTicks = now, UpdatedTicks = now });
        await Audit(db, row, op, now, token); root.Version++; await db.SaveChangesAsync(token); await tx.CommitAsync(token); return op;
    }
    public async Task<PortalTradeOperationRow> ReturnAsync(PortalActor actor, ReturnTradeRequest request, bool admin, long now, CancellationToken token)
    {
        TradeRules.Request(request.RequestId); await using var db = Context(); await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token); var root = await Root(db, token);
        if (await Existing(db, actor, request.RequestId, request, token) is {} prior) return prior;
        var row = await db.TradeListings.SingleOrDefaultAsync(x => x.Id == request.ListingId, token) ?? throw new DemoException("A hirdetés nem található.", 404);
        if (row.SellerKey != Key(actor) && !admin) throw new DemoException("A hirdetés nem található.", 404);
        if (row.Status != "active" || row.Revision != request.Revision) throw new DemoException("A hirdetés állapota megváltozott.", 409);
        var op = Operation(actor, request.RequestId, request, row.Id, "return", now); row.Status = "return-pending"; row.Revision++; row.Message = "A jószág visszaadása folyamatban van.";
        db.TradeOperations.Add(op); await Audit(db, row, op, now, token); root.Version++; await db.SaveChangesAsync(token); await tx.CommitAsync(token); return op;
    }
    private static async Task<PortalWalletRow> Wallet(PortalDbContext db, string key, CancellationToken token)
    {
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO portal_wallets (Id,Total,NeedsReview) VALUES ({key},{"0"},{false}) ON DUPLICATE KEY UPDATE Id=Id", token);
        return (await db.Wallets.FromSqlInterpolated($"SELECT * FROM portal_wallets WHERE Id={key} FOR UPDATE").ToListAsync(token)).Single();
    }
    private static async Task Audit(PortalDbContext db, PortalTradeListingRow row, PortalTradeOperationRow op, long now, CancellationToken token)
    {
        var id = "trade:" + op.Id; var receipt = await db.Receipts.SingleOrDefaultAsync(x => x.Id == id, token);
        if (receipt is null) { receipt = new() { Id = id, ActorId = op.ActorId, RequestId = "trade-" + op.Id, Hash = op.Id, RealmId = row.RealmId, CharacterId = op.Action == "deliver" && row.Kind != "character" ? row.ReceiverCharacter : row.SourceCharacter, Action = "Trade:" + op.Action }; db.Receipts.Add(receipt); }
        receipt.Status = op.Status; receipt.Message = row.Message; receipt.AtTicks = now; receipt.NativeJobId = op.Proof;
        receipt.ContextJson = Payload(new { listingId = row.Id, orderId = row.OrderId, sellerAccount = row.SellerId, buyerAccount = row.BuyerId, sourceCharacter = row.SourceCharacter, receiverCharacter = row.ReceiverCharacter });
        db.Audit.Add(new() { RealmId = row.RealmId, Actor = op.ActorName, Action = "Trade:" + op.Action, Result = row.Message, AtTicks = now });
    }
}
