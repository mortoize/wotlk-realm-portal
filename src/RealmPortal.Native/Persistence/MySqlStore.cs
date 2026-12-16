using System.Data;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RealmPortal.Contracts;
using RealmPortal.Native.Store;

namespace RealmPortal.Native.Persistence;

public sealed partial class MySqlStore(PortalDataOptions options)
{
 private PortalDbContext Context()=>new(new DbContextOptionsBuilder<PortalDbContext>().UseMySql(options.ConnectionString,new MySqlServerVersion(Version.Parse(options.ServerVersion))).Options);
 private static StorePolicy Policy(PortalStorePolicyRow? row)=>JsonSerializer.Deserialize<StorePolicy>(row?.PolicyJson??"{}")! with{Revision=row?.Revision??0};
 public static StoreTemplate Template(PortalStoreItemRow row)=>JsonSerializer.Deserialize<StoreTemplate>(row.TemplateJson)??throw new InvalidDataException("Invalid store template.");
 public static string State(PortalStoreItemRow row)=>row.SourceEvidence.Length>0?"approved":row.State;
 public static bool Eligible(PortalStoreItemRow row){var t=Template(row);return StoreContentRules.Safe(row.Quality,row.Name,t.Flags,t.FlagsExtra);}
 public static StoreProduct Product(PortalStoreItemRow row,bool enabled=true)
 {
  var template=Template(row);var permitted=Eligible(row);
  var reason=!permitted||row.Disabled?"Ez a tétel jelenleg nem vásárolható.":!enabled?"A Store jelenleg szünetel.":!row.Included?"A tételre nem illeszkedik engedélyező Store-szabály.":State(row)!="approved"?"A Pre-ICC eredet még nem igazolt.":row.Price is null?"A tétel árazásra vár.":"";
  return new(row.ItemId,row.Name,row.Category,row.Slot,row.Quality,row.ItemLevel,row.RequiredLevel,template.BindingName,row.SourceEvidence.Length>0?row.SourceEvidence:row.Source,row.Price,reason.Length==0,reason,template.LearnSpellId,StoreTaxonomy.Key(row.Category,row.Subclass),row.PriceRule,template.Origins);
 }
 // Filter before count/sort/page, including catalogs imported before this policy existed.
 private static IQueryable<PortalStoreItemRow> EligibleRows(PortalDbContext db)=>db.StoreItems.FromSqlInterpolated($"SELECT * FROM portal_store_items WHERE Quality BETWEEN 0 AND 7 AND NOT (LOWER(Name) REGEXP {StoreContentRules.TestNamePattern}) AND (COALESCE(JSON_EXTRACT(TemplateJson,'$.Flags'),0) & 16)=0 AND (COALESCE(JSON_EXTRACT(TemplateJson,'$.FlagsExtra'),0) & 2048)=0").AsNoTracking();
 public async Task<(StorePolicy Policy,string Version,PortalStoreItemRow? Item)> ItemAsync(string realm,int id,CancellationToken token)
 {
  await using var db=Context();await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead,token);
  var p=await db.StorePolicies.AsNoTracking().SingleOrDefaultAsync(x=>x.RealmId==realm,token);var item=await db.StoreItems.AsNoTracking().SingleOrDefaultAsync(x=>x.RealmId==realm&&x.ItemId==id,token);
  await tx.CommitAsync(token);return(Policy(p),p?.CatalogVersion??"",item);
 }
 private static IQueryable<PortalStoreItemRow> Filter(PortalDbContext db,StoreQuery q,bool admin,StorePolicy policy)
 {
  var rows=EligibleRows(db).Where(x=>x.RealmId==q.RealmId);
  if(!admin){var qualities=StoreRuleEngine.Qualities(policy);var categories=StoreRuleEngine.Rules(policy).Where(x=>x.Enabled&&x.Include).SelectMany(x=>x.Categories??["weapon","armor","mount","companion"]).Select(StoreTaxonomy.Canonical).Distinct().ToArray();rows=rows.Where(x=>qualities.Contains(x.Quality)&&(categories.Contains(x.Category)||x.Category=="pet"&&categories.Contains("companion")));}
  if(!admin)rows=rows.Where(x=>x.Included&&!x.Disabled&&(x.State=="approved"||x.SourceEvidence!=""));
  else rows=q.State switch{"approved"=>rows.Where(x=>x.State=="approved"||x.SourceEvidence!=""),"excluded"=>rows.Where(x=>x.State=="excluded"&&x.SourceEvidence==""),"review"=>rows.Where(x=>x.State=="review"&&x.SourceEvidence==""),"unpriced"=>rows.Where(x=>x.Price==null),"included"=>rows.Where(x=>x.Included),"omitted"=>rows.Where(x=>!x.Included),_=>rows};
  if(q.Category!="all")rows=rows.Where(x=>x.Category==q.Category||q.Category=="companion"&&x.Category=="pet");
  if(q.Taxon!="all"){var t=StoreTaxonomy.Taxa.Single(x=>x.Key==q.Taxon);rows=rows.Where(x=>(x.Category==t.Category||t.Category=="companion"&&x.Category=="pet")&&(t.Subclass<0||x.Subclass==t.Subclass));}
  if(q.Source!="all"){var mask=StoreTaxonomy.Mask(q.Source);rows=rows.Where(x=>(x.SourceMask&mask)!=0||q.Source=="manual"&&x.SourceEvidence!="");}
  if(q.Quality is {} quality)rows=rows.Where(x=>x.Quality==quality);
  if(q.Slot!="all")rows=rows.Where(x=>x.Slot==q.Slot);
  if(q.MinItemLevel is {} min)rows=rows.Where(x=>x.ItemLevel>=min);
  if(q.MaxItemLevel is {} max)rows=rows.Where(x=>x.ItemLevel<=max);
  if(q.Search.Length>0){var text=q.Search.ToLowerInvariant();var exact=int.TryParse(text,out var id)?id:0;rows=rows.Where(x=>x.ItemId==exact||x.Name.ToLower().Contains(text)||x.Source.ToLower().Contains(text)||x.SourceEvidence.ToLower().Contains(text));}
  return rows;
 }
 public async Task<(PortalStoreItemRow[] Rows,int Total,int Page,int Pages,StorePolicy Policy,string Version)> PageAsync(StoreQuery request,bool admin,int? level,int? classId,CancellationToken token)
 {
  var q=StorePricing.Validate(request,admin);await using var db=Context();await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead,token);
  var policy=await db.StorePolicies.AsNoTracking().SingleOrDefaultAsync(x=>x.RealmId==q.RealmId,token);var rows=Filter(db,q,admin,Policy(policy));
  // Class filtering uses the stored native mask, not a browser's asserted class.
  if(q.Usable)
  {
   if(level is null||classId is null)throw new DemoException("A használhatósági szűrőhöz válassz saját karaktert.");
   var mask=1L<<(classId.Value-1);rows=rows.Where(x=>x.RequiredLevel<=level&&x.ClassMask!=0&&(x.ClassMask==-1||(x.ClassMask&mask)!=0));
  }
  var total=await rows.CountAsync(token);var pages=Math.Max(1,(total+q.PageSize-1)/q.PageSize);var page=Math.Min(q.Page,pages);
  var ordered=q.Sort switch
  {
   "price"=>q.Descending?rows.OrderByDescending(x=>x.Price!=null).ThenByDescending(x=>x.Price!.Length).ThenByDescending(x=>x.Price):rows.OrderByDescending(x=>x.Price!=null).ThenBy(x=>x.Price!.Length).ThenBy(x=>x.Price),
   "ilvl"=>q.Descending?rows.OrderByDescending(x=>x.ItemLevel):rows.OrderBy(x=>x.ItemLevel),
   "level"=>q.Descending?rows.OrderByDescending(x=>x.RequiredLevel):rows.OrderBy(x=>x.RequiredLevel),
   _=>q.Descending?rows.OrderByDescending(x=>x.Name):rows.OrderBy(x=>x.Name)
  };
  var data=await ordered.ThenBy(x=>x.ItemId).Skip((page-1)*q.PageSize).Take(q.PageSize).ToArrayAsync(token);await tx.CommitAsync(token);
  return(data,total,page,pages,Policy(policy),policy?.CatalogVersion??"");
 }
 public async Task<StoreAdministration> AdministrationAsync(string realm,CancellationToken token)
 {
  await using var db=Context();await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead,token);
  var p=await db.StorePolicies.AsNoTracking().SingleOrDefaultAsync(x=>x.RealmId==realm,token);var rows=EligibleRows(db).Where(x=>x.RealmId==realm);
  var total=await rows.CountAsync(token);var approved=await rows.CountAsync(x=>x.State=="approved"||x.SourceEvidence!="",token);var excluded=await rows.CountAsync(x=>x.State=="excluded"&&x.SourceEvidence=="",token);var unpriced=await rows.CountAsync(x=>x.Price==null,token);var included=await rows.CountAsync(x=>x.Included&&!x.Disabled&&(x.State=="approved"||x.SourceEvidence!=""),token);await tx.CommitAsync(token);
  return new(Policy(p),p?.CatalogVersion??"",p?.RefreshedTicks is {} ticks?new DateTimeOffset(ticks,TimeSpan.Zero):null,total,approved,excluded,total-approved-excluded,unpriced,included);
 }
 private static async Task Lock(PortalDbContext db,CancellationToken token)
 {
  var root=await db.Configurations.FromSqlRaw("SELECT * FROM portal_configuration WHERE Id=1 FOR UPDATE").ToArrayAsync(token);
  if(root.Length!=1)throw new DemoException("A portál beállítása még nem teljes.",503);
 }
 private static async Task<PortalStorePolicyRow> Edit(PortalDbContext db,string realm,int expected,CancellationToken token)
 {
  var row=await db.StorePolicies.SingleOrDefaultAsync(x=>x.RealmId==realm,token);
  if((row?.Revision??0)!=expected)throw new DemoException("A Store beállítása időközben változott. Frissítsd a nézetet.",409);
  if(row is null){row=new(){RealmId=realm};db.StorePolicies.Add(row);}row.Revision++;return row;
 }
 private static bool SameTemplate(StoreTemplate a,StoreTemplate b)=>a.NativeHash.Length>0&&a.NativeHash==b.NativeHash&&a.Flags==b.Flags&&a.FlagsExtra==b.FlagsExtra||a.Fingerprint==b.Fingerprint;
 private static void Apply(PortalStoreItemRow row,StorePolicy policy)
 {
  var template=Template(row);var result=StoreRuleEngine.Evaluate(template,policy,row.PriceOverride,row.SourceEvidence);
  row.Included=result.Included;row.Price=result.Price;row.PriceRule=result.RuleName;row.Subclass=template.Subclass;
  row.SourceMask=(template.Origins??[]).Aggregate(0,(mask,o)=>mask|StoreTaxonomy.Mask(o.Kind)|(o.Triumph>0?StoreTaxonomy.Mask("eot"):0)|(o.Frost>0?StoreTaxonomy.Mask("eof"):0));if(row.SourceEvidence.Length>0)row.SourceMask|=StoreTaxonomy.Mask("manual");
 }
 public async Task ReplaceAsync(string realm,int expected,PortalStoreItemRow[] imported,string actor,long now,CancellationToken token)
 {
  if(imported.Length>50000||imported.Any(x=>x.RealmId!=realm)||imported.Select(x=>x.ItemId).Distinct().Count()!=imported.Length)throw new InvalidDataException("Invalid imported store catalog.");
  imported=imported.Where(Eligible).ToArray();
  await using var db=Context();await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted,token);await Lock(db,token);var p=await Edit(db,realm,expected,token);
  var previous=await db.StoreItems.AsNoTracking().Where(x=>x.RealmId==realm).ToDictionaryAsync(x=>x.ItemId,token);
  foreach(var row in imported)
  {
   if(previous.TryGetValue(row.ItemId,out var old)){row.Disabled=old.Disabled;row.PriceOverride=old.PriceOverride;if(SameTemplate(Template(old),Template(row))&&old.Source==row.Source&&old.State==row.State)row.SourceEvidence=old.SourceEvidence;}
   Apply(row,Policy(p));
  }
  await db.StoreItems.Where(x=>x.RealmId==realm).ExecuteDeleteAsync(token);db.StoreItems.AddRange(imported);p.CatalogVersion=Guid.NewGuid().ToString("N");p.RefreshedTicks=now;p.PolicyJson=JsonSerializer.Serialize(Policy(p) with{Enabled=false,Revision=0});
  db.Audit.Add(new(){RealmId=realm,Actor=actor,Action="Store:Refresh",Reason="",Result=$"{imported.Length} · {p.CatalogVersion}",AtTicks=now});await db.SaveChangesAsync(token);await tx.CommitAsync(token);
 }
 public async Task SavePolicyAsync(string realm,StorePolicy policy,string actor,long now,CancellationToken token)
 {
  StorePricing.Validate(policy);await using var db=Context();await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted,token);await Lock(db,token);var p=await Edit(db,realm,policy.Revision,token);
  if(policy.Enabled&&p.CatalogVersion.Length==0)throw new DemoException("Aktiválás előtt frissítsd és ellenőrizd a katalógust.");
  p.PolicyJson=JsonSerializer.Serialize(policy with{Revision=0});var rows=await db.StoreItems.Where(x=>x.RealmId==realm).ToArrayAsync(token);
  foreach(var row in rows)Apply(row,policy);
  db.Audit.Add(new(){RealmId=realm,Actor=actor,Action="Store:Policy",Result="Revision "+p.Revision,AtTicks=now});await db.SaveChangesAsync(token);await tx.CommitAsync(token);
 }
 public async Task SaveItemAsync(string realm,StoreItemUpdate update,string actor,long now,CancellationToken token)
 {
  update=update with{SourceEvidence=(update.SourceEvidence??"").Trim()};
  if(update.ItemId<1||update.SourceEvidence.Length>1000||update.SourceEvidence.Length is >0 and <20)throw new DemoException("A forrás igazolása 20–1000 karakter legyen.");
  if(update.PriceOverride is not null)StorePricing.Amount(update.PriceOverride,false);
  await using var db=Context();await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted,token);await Lock(db,token);var p=await Edit(db,realm,update.ExpectedRevision,token);
  var row=await db.StoreItems.SingleOrDefaultAsync(x=>x.RealmId==realm&&x.ItemId==update.ItemId,token)??throw new DemoException("A Store-tétel nem található.",404);
  if(!Eligible(row))throw new DemoException("Ez a tétel jelenleg nem vásárolható.",409);
  row.PriceOverride=update.PriceOverride;row.Disabled=update.Disabled;row.SourceEvidence=(update.SourceEvidence??"").Trim();Apply(row,Policy(p));
  db.Audit.Add(new(){RealmId=realm,Actor=actor,Action="Store:Item:"+update.ItemId,Reason=row.SourceEvidence,Result="Revision "+p.Revision,AtTicks=now});await db.SaveChangesAsync(token);await tx.CommitAsync(token);
 }
}
