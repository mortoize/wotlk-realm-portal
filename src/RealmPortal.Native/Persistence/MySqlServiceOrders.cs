using System.Data;
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RealmPortal.Contracts;
using RealmPortal.Native.Payments;

namespace RealmPortal.Native.Persistence;

/// <summary>Quotes, SHARD holds, fulfillment and audit records use the portal database only.</summary>
public sealed class MySqlServiceOrders(PortalDataOptions options)
{
    private static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web);
    private PortalDbContext Context()=>new(new DbContextOptionsBuilder<PortalDbContext>().UseMySql(options.ConnectionString,new MySqlServerVersion(Version.Parse(options.ServerVersion))).Options);
    public static string ActorKey(PortalActor actor)=>PortalPayments.ActorKey(actor);
    public static bool Terminal(string status)=>status is "completed" or "failed" or "cancelled" or "expired" or "no_changes";
    public static QuoteInfo Quote(PortalServiceQuoteRow row)=>JsonSerializer.Deserialize<QuoteInfo>(row.QuoteJson,Json)??throw new InvalidDataException("Invalid service quote.");
    public static OrderInfo Projection(PortalServiceOrderRow row)=>new(row.Id,row.DisplayName??PlayerServices.Name(row.Kind),row.Target,row.RealmId,row.Price,row.Status,row.QuoteId,new(row.CreatedTicks,TimeSpan.Zero),row.Message,row.CanCancel??(row.Status=="held"?true:null));
    public async Task SaveQuoteAsync(PortalActor actor,QuoteInfo quote,string context,int revision,CancellationToken token)
    {
        await using var db=Context();
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted,token);var root=await LockRoot(db,token);
        var now=quote.ExpiresAt.AddMinutes(-5).UtcTicks;var purgeBefore=now-TimeSpan.FromDays(1).Ticks;
        await db.ServiceQuotes.Where(x=>x.ActorKey==ActorKey(actor)&&x.ExpiresTicks<purgeBefore&&!db.ServiceOrders.Any(o=>o.QuoteId==x.Id)).ExecuteDeleteAsync(token);
        if(await db.ServiceQuotes.CountAsync(x=>x.ActorKey==ActorKey(actor)&&x.ExpiresTicks>now,token)>=100)throw new DemoException("Túl sok függő ajánlat. Várd meg a korábbi ajánlatok lejáratát.",429);
        db.ServiceQuotes.Add(new(){Id=quote.Id,ActorKey=ActorKey(actor),QuoteJson=JsonSerializer.Serialize(quote,Json),Context=context,SettingsRevision=revision,ExpiresTicks=quote.ExpiresAt.UtcTicks});
        root.Version++;await db.SaveChangesAsync(token);await tx.CommitAsync(token);
    }
    public async Task<PortalServiceQuoteRow> GetQuoteAsync(PortalActor actor,string id,CancellationToken token)
    {
        await using var db=Context();return await db.ServiceQuotes.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id&&x.ActorKey==ActorKey(actor),token)??throw new DemoException("Az ajánlat nem található.",404);
    }
    public async Task<PortalServiceOrderRow?> FindRequestAsync(PortalActor actor,string request,CancellationToken token)
    {await using var db=Context();return await db.ServiceOrders.AsNoTracking().SingleOrDefaultAsync(x=>x.ActorKey==ActorKey(actor)&&x.RequestId==request,token);}
    public async Task<PortalServiceOrderRow> FindAsync(string id,CancellationToken token)
    {await using var db=Context();return await db.ServiceOrders.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id,token)??throw new DemoException("A rendelés nem található.",404);}
    public async Task<OrderInfo[]> ListAsync(PortalActor actor,string[]? adminRealms,CancellationToken token)
    {
        await using var db=Context();var query=db.ServiceOrders.AsNoTracking();
        query=adminRealms is null?query.Where(x=>x.ActorKey==ActorKey(actor)):query.Where(x=>adminRealms.Contains(x.RealmId));
        return (await query.OrderByDescending(x=>x.CreatedTicks).ThenBy(x=>x.Id).Take(100).ToArrayAsync(token)).Select(Projection).ToArray();
    }
    public async Task<bool> ActiveCharacterAsync(string realm,string character,CancellationToken token)
    {await using var db=Context();var key="character:"+realm+":"+character;return await db.ServiceOrders.AnyAsync(x=>x.ActiveTargetKey==key,token);}
    public async Task<PortalServiceOrderRow[]> PendingAsync(string? after,long now,CancellationToken token)
    {
        await using var db=Context();var before=now-TimeSpan.FromSeconds(30).Ticks;
        return await db.ServiceOrders.AsNoTracking().Where(x=>x.ActiveTargetKey!=null&&x.Status!="held"&&x.CreatedTicks<before&&x.ReconcileUntilTicks<=now&&
            (x.Kind=="profession"||x.Kind=="recipes"||x.Kind=="ff"||x.Kind=="dm"||x.Kind=="pb")&&(after==null||string.Compare(x.Id,after)>0))
            .OrderBy(x=>x.Id).Take(5).ToArrayAsync(token);
    }
    public async Task<string?> ClaimAsync(string id,long now,CancellationToken token)
    {
        await using var db=Context();var lease=Guid.NewGuid().ToString("N");var until=now+TimeSpan.FromMinutes(2).Ticks;
        var count=await db.ServiceOrders.Where(x=>x.Id==id&&x.ActiveTargetKey!=null&&x.ReconcileUntilTicks<=now)
            .ExecuteUpdateAsync(set=>set.SetProperty(x=>x.ReconcileLease,lease).SetProperty(x=>x.ReconcileUntilTicks,until),token);
        return count==1?lease:null;
    }
    public async Task ReleaseAsync(string id,string lease,CancellationToken token)
    {await using var db=Context();await db.ServiceOrders.Where(x=>x.Id==id&&x.ReconcileLease==lease).ExecuteUpdateAsync(set=>set.SetProperty(x=>x.ReconcileLease,(string?)null).SetProperty(x=>x.ReconcileUntilTicks,0L),token);}
    public async Task<PortalServiceQuoteRow> StoredQuoteAsync(PortalServiceOrderRow order,CancellationToken token)
    {
        await using var db=Context();var row=await db.ServiceQuotes.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==order.QuoteId&&x.ActorKey==order.ActorKey,token)??throw new InvalidDataException("Missing stored order quote.");
        var q=Quote(row);if(q.Kind!=order.Kind||q.RealmId!=order.RealmId||q.CharacterId!=order.CharacterId)throw new InvalidDataException("Stored order scope mismatch.");
        return row;
    }
    public async Task<NativeReceipt[]> PendingAdminProfessionsAsync(string? after,CancellationToken token)
    {
        await using var db=Context();
        return(await db.Receipts.AsNoTracking().Where(x=>x.Action=="AdminProfession"&&x.ContextJson!=null&&x.Status!="completed"&&x.Status!="failed"&&x.Status!="cancelled"&&x.Status!="no_changes"&&(after==null||string.Compare(x.Id,after)>0))
            .OrderBy(x=>x.Id).Take(5).ToArrayAsync(token))
            .Select(x=>new NativeReceipt(x.ActorId,x.RequestId,x.Hash,x.RealmId,x.CharacterId,x.Action,x.Reason,x.Status,x.Message,new(x.AtTicks,TimeSpan.Zero),x.NativeJobId,x.ContextJson)).ToArray();
    }
    private static async Task<PortalConfigurationRow> LockRoot(PortalDbContext db,CancellationToken token)=>
        (await db.Configurations.FromSqlRaw("SELECT * FROM portal_configuration WHERE Id=1 FOR UPDATE").ToListAsync(token)).Single();
    public async Task<(PortalServiceOrderRow Order,bool New)> ReserveAsync(PortalActor actor,CommandRequest request,PortalServiceQuoteRow quote,string targetKey,long now,CancellationToken token)
    {
        await using var db=Context();await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted,token);
        var root=await LockRoot(db,token);var hash=NativeRequestFingerprint.Hash(request);
        if(await db.ServiceOrders.SingleOrDefaultAsync(x=>x.ActorKey==ActorKey(actor)&&x.RequestId==request.RequestId,token) is {} prior)
        {Check(prior,hash);return(prior,false);}
        if(quote.ActorKey!=ActorKey(actor)||quote.Id!=request.QuoteId)throw new DemoException("Az ajánlat nem található.",404);
        if(quote.ExpiresTicks<=now||quote.SettingsRevision!=root.Revision)throw new DemoException("Az ajánlat lejárt vagy az árazás megváltozott. Kérj új ajánlatot.",409);
        if(await db.ServiceOrders.AnyAsync(x=>x.QuoteId==quote.Id,token))throw new DemoException("Az ajánlatot már felhasználtad.",409);
        if(await db.ServiceOrders.AnyAsync(x=>x.ActiveTargetKey==targetKey,token))throw new DemoException("Ehhez a célhoz már tartozik folyamatban lévő rendelés.",409);
        if(await db.Receipts.AnyAsync(x=>x.ActorId==actor.AccountId&&x.RequestId==request.RequestId,token))throw new DemoException("A kérésazonosító már használatban van.",409);
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO portal_wallets (Id,Total,NeedsReview) VALUES ({ActorKey(actor)},{"0"},{false}) ON DUPLICATE KEY UPDATE Id=Id",token);
        var wallet=(await db.Wallets.FromSqlInterpolated($"SELECT * FROM portal_wallets WHERE Id={ActorKey(actor)} FOR UPDATE").ToListAsync(token)).Single();
        var held=(await db.ServiceOrders.AsNoTracking().Where(x=>x.ActorKey==ActorKey(actor)&&x.ActiveTargetKey!=null).Select(x=>x.Price).ToArrayAsync(token)).Aggregate(BigInteger.Zero,(sum,p)=>sum+BigInteger.Parse(p,CultureInfo.InvariantCulture));
        var q=Quote(quote);var price=BigInteger.Parse(ServicePricing.Amount(q.Price),CultureInfo.InvariantCulture);
        if(wallet.NeedsReview||BigInteger.Parse(wallet.Total,CultureInfo.InvariantCulture)-held<price)throw new DemoException("Nincs elegendő elérhető SHARD.",409);
        var id="s"+Guid.NewGuid().ToString("N")[1..];
        var order=new PortalServiceOrderRow{Id=id,ActorKey=ActorKey(actor),ActorId=actor.AccountId,ActorName=actor.Name,RequestId=request.RequestId,RequestHash=hash,QuoteId=q.Id,RealmId=q.RealmId,Kind=q.Kind,CharacterId=q.CharacterId,Target=q.Target,DisplayName=q.Name,Price=q.Price,NativeRequestId="rp-"+id,ActiveTargetKey=targetKey,CreatedTicks=now,UpdatedTicks=now,Message="A SHARD-foglalás elkészült; a művelet indításra vár."};
        db.ServiceOrders.Add(order);await Audit(db,order,actor.Name,"",now,token);root.Version++;
        await db.SaveChangesAsync(token);await tx.CommitAsync(token);return(order,true);
    }
    public static void Check(PortalServiceOrderRow order,string hash){if(order.RequestHash!=hash)throw new DemoException("Azonos kérésazonosítóhoz eltérő tartalom tartozik.",409);}
    public async Task<bool> BeginDispatchAsync(string id,long now,CancellationToken token)
    {
        await using var db=Context();await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted,token);var root=await LockRoot(db,token);
        var row=await db.ServiceOrders.SingleAsync(x=>x.Id==id,token);if(row.Status!="held")return false;
        row.Status="dispatching";row.Message="A művelet indítása folyamatban van.";row.UpdatedTicks=now;root.Version++;await Audit(db,row,row.ActorName,"",now,token);
        await db.SaveChangesAsync(token);await tx.CommitAsync(token);return true;
    }
    public async Task<PortalServiceOrderRow> UpdateAsync(string id,ServiceOutcome outcome,string operatorName,string reason,long now,CancellationToken token,bool manual=false)
    {
        await using var db=Context();await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted,token);var root=await LockRoot(db,token);
        var row=await db.ServiceOrders.SingleAsync(x=>x.Id==id,token);
        if(row.Kind=="trade")throw new DemoException("A Trade-rendelés a piactéren kezelhető.",409);
        if(Terminal(row.Status))return row;
        if(!manual&&row.Status==outcome.Status&&row.Message==outcome.Message&&(outcome.OperationId is null||outcome.OperationId==row.NativeOperationId)&&outcome.CanCancel==row.CanCancel)return row;
        if(manual&&row.Status is not ("unknown" or "dispatching"))throw new DemoException("Csak bizonytalan rendelés zárható le kézzel.",409);
        if(manual&&row.UpdatedTicks>now-TimeSpan.FromMinutes(3).Ticks)throw new DemoException("A kérés még folyamatban lehet. A kézi egyeztetéssel várj legalább három percet az utolsó állapotváltozás után.",409);
        // A reserve cancellation cannot race with a dispatcher that already won the state transition.
        if(outcome.Status=="cancelled"&&row.Status!="held"&&outcome.OperationId=="local-reservation")throw new DemoException("A művelet indítása már megkezdődött. Frissítsd az állapotot.",409);
        if(outcome.Status=="completed")
        {
            var wallet=(await db.Wallets.FromSqlInterpolated($"SELECT * FROM portal_wallets WHERE Id={row.ActorKey} FOR UPDATE").ToListAsync(token)).Single();
            var amount=BigInteger.Parse(row.Price,CultureInfo.InvariantCulture);var total=BigInteger.Parse(wallet.Total,CultureInfo.InvariantCulture);
            if(total<amount)throw new InvalidDataException("Service hold exceeds wallet balance.");
            wallet.Total=(total-amount).ToString(CultureInfo.InvariantCulture);
            db.Ledger.Add(new(){Id=row.Id+":debit",PaymentId=row.Id,ActorKey=row.ActorKey,Label=PlayerServices.Name(row.Kind),Amount=(-amount).ToString(CultureInfo.InvariantCulture),AtTicks=now});
        }
        row.Status=outcome.Status;row.Message=outcome.Message;row.NativeOperationId=outcome.OperationId??row.NativeOperationId;row.UpdatedTicks=now;row.CanCancel=outcome.CanCancel;
        if(Terminal(row.Status))row.ActiveTargetKey=null;
        await Audit(db,row,operatorName,reason,now,token);root.Version++;await db.SaveChangesAsync(token);await tx.CommitAsync(token);return row;
    }
    private static async Task Audit(PortalDbContext db,PortalServiceOrderRow row,string actor,string reason,long now,CancellationToken token)
    {
        var id=row.ActorId+":"+row.RequestId;var receipt=await db.Receipts.SingleOrDefaultAsync(x=>x.Id==id,token);
        if(receipt is null){receipt=new(){Id=id,ActorId=row.ActorId,RequestId=row.RequestId,Hash=row.RequestHash,RealmId=row.RealmId,CharacterId=row.CharacterId,Action="PlayerService:"+row.Kind};db.Receipts.Add(receipt);}
        receipt.Status=row.Status;receipt.Message=row.Message;receipt.AtTicks=now;
        if(reason.Length>0)receipt.Reason=reason;
        db.Audit.Add(new(){RealmId=row.RealmId,Actor=actor,Action="PlayerService:"+row.Kind,Reason=reason,Result=row.Id+" · "+row.Status+" · "+row.Message,AtTicks=now});
    }
}
