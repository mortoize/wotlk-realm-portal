using Microsoft.EntityFrameworkCore;
using RealmPortal.Contracts;
namespace RealmPortal.Native.Persistence;

public interface IOperationLogStore
{Task<OperationLogPage> QueryLogAsync(OperationLogQuery query,string[] realms,bool global,CancellationToken token=default);}

public sealed partial class MySqlPortalDocumentStore : IOperationLogStore
{
 public async Task<OperationLogPage> QueryLogAsync(OperationLogQuery query,string[] realms,bool global,CancellationToken token=default)
 {
  OperationLogRules.Validate(query);await InitializeAsync(token);await using var db=Context();await using var snapshot=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead,token);var term=query.Search.Trim().ToLowerInvariant();
  if(query.Kind=="operations")
  {
   var rows=db.Receipts.AsNoTracking().Where(r=>r.RealmId!="global"&&realms.Contains(r.RealmId));
   if(query.Realm!="all")rows=rows.Where(r=>r.RealmId==query.Realm);
   if(query.Status!="all")rows=rows.Where(r=>r.Status==query.Status);
   if(term.Length>0)rows=rows.Where(r=>r.ActorId.ToLower().Contains(term)||r.Action.ToLower().Contains(term)||r.Reason.ToLower().Contains(term)||r.Message.ToLower().Contains(term)||r.RequestId.ToLower().Contains(term)||r.CharacterId!=null&&r.CharacterId.ToLower().Contains(term));
   if(query.From is {} from){var ticks=from.UtcTicks;rows=rows.Where(r=>r.AtTicks>=ticks);}if(query.To is {} to){var ticks=to.UtcTicks;rows=rows.Where(r=>r.AtTicks<=ticks);}
   var total=await rows.CountAsync(token);var pages=Math.Max(1,(total+query.PageSize-1)/query.PageSize);var page=Math.Min(query.Page,pages);
   var sorted=query.Descending?rows.OrderByDescending(r=>r.AtTicks).ThenByDescending(r=>r.Id):rows.OrderBy(r=>r.AtTicks).ThenBy(r=>r.Id);
   var values=await sorted.Skip((page-1)*query.PageSize).Take(query.PageSize).ToArrayAsync(token);await snapshot.CommitAsync(token);
   return new(values.Select(r=>new OperationLogEntry(r.Id,"operations",r.RealmId,"Account "+r.ActorId,r.ActorId,r.Action,r.Status,r.CharacterId,r.Reason,r.Message,new(r.AtTicks,TimeSpan.Zero),r.RequestId,r.NativeJobId)).ToArray(),total,page,query.PageSize,pages);
  }
  else
  {
   var rows=db.Audit.AsNoTracking().Where(r=>r.RealmId=="global"?global:realms.Contains(r.RealmId));
   if(query.Realm!="all")rows=rows.Where(r=>r.RealmId==query.Realm);
   if(query.Status is not("all" or "recorded"))rows=rows.Where(r=>false);
   if(term.Length>0)rows=rows.Where(r=>r.Actor.ToLower().Contains(term)||r.Action.ToLower().Contains(term)||r.Reason.ToLower().Contains(term)||r.Result.ToLower().Contains(term));
   if(query.From is {} from){var ticks=from.UtcTicks;rows=rows.Where(r=>r.AtTicks>=ticks);}if(query.To is {} to){var ticks=to.UtcTicks;rows=rows.Where(r=>r.AtTicks<=ticks);}
   var total=await rows.CountAsync(token);var pages=Math.Max(1,(total+query.PageSize-1)/query.PageSize);var page=Math.Min(query.Page,pages);
   var sorted=query.Descending?rows.OrderByDescending(r=>r.AtTicks).ThenByDescending(r=>r.Id):rows.OrderBy(r=>r.AtTicks).ThenBy(r=>r.Id);
   var values=await sorted.Skip((page-1)*query.PageSize).Take(query.PageSize).ToArrayAsync(token);await snapshot.CommitAsync(token);
   return new(values.Select(r=>new OperationLogEntry("audit:"+r.Id,"audit",r.RealmId,r.Actor,null,r.Action,"recorded",null,r.Reason,r.Result,new(r.AtTicks,TimeSpan.Zero))).ToArray(),total,page,query.PageSize,pages);
  }
 }
}
