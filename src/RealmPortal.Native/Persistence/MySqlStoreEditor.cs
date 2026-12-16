using System.Data;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RealmPortal.Contracts;
using RealmPortal.Native.Store;
namespace RealmPortal.Native.Persistence;
public sealed partial class MySqlStore
{
 public async Task<StorePolicyPreview> PreviewAsync(string realm,StorePolicy policy,CancellationToken token,string[]? allowedCategories=null)
 {
  StorePricing.Validate(policy);await using var db=Context();await using var snapshot=await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead,token);
  var saved=await db.StorePolicies.AsNoTracking().SingleOrDefaultAsync(x=>x.RealmId==realm,token);
  if((saved?.Revision??0)!=policy.Revision)throw new DemoException("A Store beállítása időközben változott. Frissítsd a nézetet.",409);
  var candidates=EligibleRows(db).Where(x=>x.RealmId==realm);if(allowedCategories is not null)candidates=candidates.Where(x=>allowedCategories.Contains(x.Category)||x.Category=="pet"&&allowedCategories.Contains("companion"));
  var rows=await candidates.ToArrayAsync(token);
  static bool Offered(PortalStoreItemRow row)=>row.Included&&!row.Disabled&&State(row)=="approved"&&row.Price is not null;
  var before=rows.Where(Offered).ToDictionary(x=>x.ItemId,x=>x.Price!);
  foreach(var row in rows)Apply(row,policy);var included=rows.Where(Offered).ToArray();var after=included.Select(x=>x.ItemId).ToHashSet();
  var common=included.Where(x=>before.ContainsKey(x.ItemId)).ToArray();
  int Compare(PortalStoreItemRow row)=>System.Numerics.BigInteger.Parse(row.Price!,System.Globalization.CultureInfo.InvariantCulture).CompareTo(System.Numerics.BigInteger.Parse(before[row.ItemId],System.Globalization.CultureInfo.InvariantCulture));
  var changes=included.OrderByDescending(x=>!before.TryGetValue(x.ItemId,out var previous)||previous!=x.Price).ThenByDescending(x=>Template(x).IsHeroic).ThenBy(x=>x.ItemLevel).ThenBy(x=>x.ItemId).Take(12).Select(x=>new StorePriceChange(Product(x),before.GetValueOrDefault(x.ItemId))).ToArray();
  await snapshot.CommitAsync(token);
  return new(rows.Length,included.Length,included.Length,included.OrderBy(x=>x.Name).Take(12).Select(x=>new StoreReviewProduct(Product(x),State(x),x.PriceOverride,x.Disabled,x.SourceEvidence)).ToArray(),common.Count(x=>Compare(x)>0),common.Count(x=>Compare(x)<0),common.Count(x=>Compare(x)==0),included.Count(x=>!before.ContainsKey(x.ItemId)),before.Keys.Count(id=>!after.Contains(id)),included.Count(x=>x.PriceOverride is not null),changes);
 }
 public async Task<(StorePolicy Policy,string Version,Dictionary<int,PortalStoreItemRow> Items)> ItemsAsync(string realm,int[] ids,CancellationToken token)
 {
  if(ids.Length>2000)throw new DemoException("Túl sok Store-tétel.");await using var db=Context();await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead,token);
  var p=await db.StorePolicies.AsNoTracking().SingleOrDefaultAsync(x=>x.RealmId==realm,token);var rows=await db.StoreItems.AsNoTracking().Where(x=>x.RealmId==realm&&ids.Contains(x.ItemId)).ToDictionaryAsync(x=>x.ItemId,token);foreach(var row in rows.Values)Apply(row,Policy(p));await tx.CommitAsync(token);return(Policy(p),p?.CatalogVersion??"",rows);
 }
 public static StoreSetDefinition Set(PortalStoreSetRow row)=>JsonSerializer.Deserialize<StoreSetDefinition>(row.DefinitionJson)??throw new InvalidDataException("Invalid Store set.");
 public async Task<(StoreSetDefinition[] Rows,int Total,int Page,int Pages)> SetsAsync(StoreQuery request,bool admin,CancellationToken token)
 {
  var q=StorePricing.Validate(request,admin);await using var db=Context();await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead,token);
  var rows=db.StoreSets.AsNoTracking().Where(x=>x.RealmId==q.RealmId);if(!admin)rows=rows.Where(x=>x.Enabled);
  if(q.Search.Length>0){var text=q.Search.ToLowerInvariant();rows=rows.Where(x=>x.Name.ToLower().Contains(text));}
  var count=await rows.CountAsync(token);var pages=Math.Max(1,(count+q.PageSize-1)/q.PageSize);var page=Math.Min(q.Page,pages);
  var result=await rows.OrderBy(x=>x.Name).ThenBy(x=>x.Id).Skip((page-1)*q.PageSize).Take(q.PageSize).ToArrayAsync(token);await tx.CommitAsync(token);return(result.Select(Set).ToArray(),count,page,pages);
 }
 public async Task<StoreSetDefinition> SetAsync(string realm,string id,CancellationToken token)
 {
  await using var db=Context();return Set(await db.StoreSets.AsNoTracking().SingleOrDefaultAsync(x=>x.RealmId==realm&&x.Id==id,token)??throw new DemoException("A szett nem található.",404));
 }
 public async Task<StoreSetDefinition> SaveSetAsync(string realm,StoreSetDefinition input,string actor,long now,CancellationToken token)
 {
  input=StoreSetRules.Validate(input);await using var db=Context();await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted,token);await Lock(db,token);
  var row=await db.StoreSets.SingleOrDefaultAsync(x=>x.RealmId==realm&&x.Id==input.Id,token);
  if((row?.Revision??0)!=input.Revision)throw new DemoException("A szett időközben változott. Frissítsd a nézetet.",409);
  if(row is null){if(await db.StoreSets.CountAsync(x=>x.RealmId==realm,token)>=1000)throw new DemoException("Legfeljebb 1000 szett hozható létre.");row=new(){RealmId=realm,Id=input.Id};db.StoreSets.Add(row);}
  var ids=input.Lines!.Select(x=>x.ItemId).Distinct().ToArray();var items=await db.StoreItems.Where(x=>x.RealmId==realm&&ids.Contains(x.ItemId)).ToDictionaryAsync(x=>x.ItemId,token);
  foreach(var line in input.Lines!)if(!items.TryGetValue(line.ItemId,out var item)||!Eligible(item))throw new DemoException("A szett nem létező vagy tiltott itemet tartalmaz.");
  if(input.Enabled&&input.Lines.Any(x=>items[x.ItemId].Disabled||!items[x.ItemId].Included||State(items[x.ItemId])!="approved"))throw new DemoException("Aktiválás előtt ellenőrizd a szett minden itemjét és kínálati szabályát.");
  StoreSetRules.Stacks(input.Lines!,items.ToDictionary(x=>x.Key,x=>Template(x.Value)));
  input=input with{Revision=row.Revision+1};row.Revision=input.Revision;row.Name=input.Name;row.Enabled=input.Enabled;row.DefinitionJson=JsonSerializer.Serialize(input);
  db.Audit.Add(new(){RealmId=realm,Actor=actor,Action="Store:Set:"+row.Id,Result="Revision "+row.Revision,AtTicks=now});await db.SaveChangesAsync(token);await tx.CommitAsync(token);return input;
 }
 public async Task DeleteSetAsync(string realm,StoreSetDelete input,string actor,long now,CancellationToken token)
 {
  await using var db=Context();await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted,token);await Lock(db,token);var row=await db.StoreSets.SingleOrDefaultAsync(x=>x.RealmId==realm&&x.Id==input.Id,token)??throw new DemoException("A szett nem található.",404);
  if(row.Revision!=input.Revision)throw new DemoException("A szett időközben változott. Frissítsd a nézetet.",409);db.StoreSets.Remove(row);db.Audit.Add(new(){RealmId=realm,Actor=actor,Action="Store:Set:Delete",Result=input.Id,AtTicks=now});await db.SaveChangesAsync(token);await tx.CommitAsync(token);
 }
}
