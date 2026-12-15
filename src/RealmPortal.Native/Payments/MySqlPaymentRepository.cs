using System.Data;
using System.Globalization;
using System.Numerics;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using RealmPortal.Contracts;
using RealmPortal.Native.Persistence;
namespace RealmPortal.Native.Payments;

/// <summary>Payment and credit writes are atomic in the portal database only.</summary>
public sealed class MySqlPaymentRepository(PortalDataOptions options):IPaymentRepository
{
 private PortalDbContext Context()=>new(new DbContextOptionsBuilder<PortalDbContext>().UseMySql(options.ConnectionString,new MySqlServerVersion(Version.Parse(options.ServerVersion))).Options);
 public async Task<PortalPaymentRow> ReserveAsync(PortalPaymentRow candidate,CancellationToken token)
 {
  await using var db=Context();
  var old=await db.Payments.AsNoTracking().SingleOrDefaultAsync(x=>x.ActorKey==candidate.ActorKey&&x.RequestId==candidate.RequestId,token);
  if(old is not null){Check(old,candidate);return old;}
  db.Payments.Add(candidate);
  try{await db.SaveChangesAsync(token);return candidate;}
  catch(DbUpdateException e)when(e.InnerException is MySqlException{Number:1062}){db.ChangeTracker.Clear();old=await db.Payments.AsNoTracking().SingleAsync(x=>x.ActorKey==candidate.ActorKey&&x.RequestId==candidate.RequestId,token);Check(old,candidate);return old;}
 }
 private static void Check(PortalPaymentRow old,PortalPaymentRow candidate){if(old.RequestHash!=candidate.RequestHash)throw new DemoException("Azonos kérésazonosítóhoz eltérő tartalom tartozik.",409);}
 public async Task<PortalPaymentRow?> FindRequestAsync(string actorKey,string requestId,CancellationToken token){await using var db=Context();return await db.Payments.AsNoTracking().SingleOrDefaultAsync(x=>x.ActorKey==actorKey&&x.RequestId==requestId,token);}
 public async Task<PortalPaymentRow?> FindAsync(string id,CancellationToken token){await using var db=Context();return await db.Payments.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id,token);}
 public async Task<PortalPaymentRow?> FindExternalAsync(string provider,string environment,string externalId,CancellationToken token){await using var db=Context();return await db.Payments.AsNoTracking().SingleOrDefaultAsync(x=>x.ProviderId==provider&&x.Environment==environment&&(x.ExternalId==externalId||x.TransactionId==externalId),token);}
 public async Task BindAsync(string id,ProviderCheckout checkout,long at,CancellationToken token)
 {
  await using var db=Context();await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted,token);
  var order=(await db.Payments.FromSqlInterpolated($"SELECT * FROM portal_payments WHERE Id={id} FOR UPDATE").ToListAsync(token)).Single();
  if(order.ExternalId is not null&&order.ExternalId!=checkout.Id)throw new DemoException("A provider rendelésazonosítója eltér.",409);
  order.ExternalId=checkout.Id;order.CheckoutUrl=checkout.Url;if(order.Status=="creating")order.Status="pending";order.UpdatedTicks=at;
  await db.SaveChangesAsync(token);await tx.CommitAsync(token);
 }
 public async Task<bool> ApplyAsync(string id,PaymentProof proof,string eventId,string hash,long at,CancellationToken token)
 {
  await using var db=Context();await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted,token);
  var order=(await db.Payments.FromSqlInterpolated($"SELECT * FROM portal_payments WHERE Id={id} FOR UPDATE").ToListAsync(token)).Single();
  var eventKey=order.ProviderId+":"+order.Environment+":"+eventId;
  if(await db.PaymentEvents.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==eventKey,token) is {} previous){if(previous.BodyHash!=hash||previous.PaymentId!=id)throw new DemoException("Eltérő ismételt webhook.",409);return true;}
  if(order.ExternalId!=proof.ExternalId||order.AmountMinor!=proof.AmountMinor||order.Currency!=proof.Currency||proof.Kind is not ("paid" or "review")||string.IsNullOrEmpty(proof.TransactionId)||proof.TransactionId.Length>128)throw new DemoException("A fizetés adatai nem egyeznek a rendeléssel.",409);
  if(order.TransactionId is not null&&order.TransactionId!=proof.TransactionId)throw new DemoException("A fizetési tranzakció eltér.",409);
  await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO portal_wallets (Id,Total,NeedsReview) VALUES ({order.ActorKey},{"0"},{false}) ON DUPLICATE KEY UPDATE Id=Id",token);
  var wallet=(await db.Wallets.FromSqlInterpolated($"SELECT * FROM portal_wallets WHERE Id={order.ActorKey} FOR UPDATE").ToListAsync(token)).Single();
  order.TransactionId=proof.TransactionId;order.UpdatedTicks=at;
  if(proof.Kind=="review"){wallet.NeedsReview=true;order.Status="review";}
  else
  {
   if(!await db.Ledger.AnyAsync(x=>x.PaymentId==id,token))
   {
    var total=BigInteger.Parse(wallet.Total,CultureInfo.InvariantCulture)+BigInteger.Parse(order.Shards,CultureInfo.InvariantCulture);var value=total.ToString(CultureInfo.InvariantCulture);ServicePricing.Amount(value);wallet.Total=value;
    db.Ledger.Add(new(){Id=id+":credit",PaymentId=id,ActorKey=order.ActorKey,Label=order.ProviderId=="dummy"?"Dummy SHARD-feltöltés":"SHARD-feltöltés",Amount=order.Shards,AtTicks=at});
   }
   if(order.Status!="review")order.Status="completed";
  }
  db.PaymentEvents.Add(new(){Id=eventKey,PaymentId=id,BodyHash=hash,Kind=proof.Kind,AtTicks=at});
  await db.SaveChangesAsync(token);await tx.CommitAsync(token);return false;
 }
 public async Task<(WalletInfo Wallet,LedgerLine[] Ledger,PortalPaymentRow[] Orders)> WalletAsync(string actorKey,CancellationToken token)
 {
  await using var db=Context();await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead,token);
  var wallet=await db.Wallets.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==actorKey,token);var total=wallet?.Total??"0";var serviceHolds=(await db.ServiceOrders.AsNoTracking().Where(x=>x.ActorKey==actorKey&&x.ActiveTargetKey!=null).Select(x=>x.Price).ToArrayAsync(token)).Aggregate(BigInteger.Zero,(sum,p)=>sum+BigInteger.Parse(p,CultureInfo.InvariantCulture));var held=wallet?.NeedsReview==true?total:serviceHolds.ToString(CultureInfo.InvariantCulture);
  var ledger=(await db.Ledger.AsNoTracking().Where(x=>x.ActorKey==actorKey).OrderByDescending(x=>x.AtTicks).ThenBy(x=>x.Id).Take(50).ToArrayAsync(token)).Select(x=>new LedgerLine(x.Label,x.Amount,x.PaymentId,new DateTimeOffset(x.AtTicks,TimeSpan.Zero))).ToArray();
  var orders=await db.Payments.AsNoTracking().Where(x=>x.ActorKey==actorKey).OrderByDescending(x=>x.CreatedTicks).ThenBy(x=>x.Id).Take(20).ToArrayAsync(token);await tx.CommitAsync(token);
  return(new(total,held,wallet?.NeedsReview==true?"0":(BigInteger.Parse(total,CultureInfo.InvariantCulture)-serviceHolds).ToString(CultureInfo.InvariantCulture)),ledger,orders);
 }
}
