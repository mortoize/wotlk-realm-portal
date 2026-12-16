using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using RealmPortal.Contracts;
using RealmPortal.Native.Persistence;
using RealmPortal.Native.Store;
using Xunit;
namespace RealmPortal.Native.Tests;

[Collection("PortalMySql")]
public sealed partial class StorePersistenceTests
{
 private static CancellationToken Token=>TestContext.Current.CancellationToken;
 private static PortalDataOptions Options()
 {
  var value=Environment.GetEnvironmentVariable("PORTAL_TEST_MYSQL");Assert.SkipWhen(string.IsNullOrEmpty(value),"Set local PORTAL_TEST_MYSQL.");var cs=new MySqlConnectionStringBuilder(value);Assert.Equal("realmportal_tests",cs.Database);Assert.Contains(cs.Server,new[]{"127.0.0.1","localhost"});Assert.Equal(17831u,cs.Port);return new(){ConnectionString=value!,ApplyMigrations=true};
 }
 private static PortalDbContext Context(PortalDataOptions o)=>new(new DbContextOptionsBuilder<PortalDbContext>().UseMySql(o.ConnectionString,new MySqlServerVersion(new Version(8,4,0))).Options);
 private static async Task<(MySqlStore Store,PortalDataOptions Options)> Setup()
 {
  var options=Options();var native=new NativeOptions{SecretsKey=new string('a',64),Realms=[new(){Id=1,Host="world",WorldDatabase="world",CharacterDatabase="characters"}]};await new MySqlPortalDocumentStore(native,options).InitializeAsync(Token);
  await using var db=Context(options);await db.StoreSets.ExecuteDeleteAsync(Token);await db.StoreItems.ExecuteDeleteAsync(Token);await db.StorePolicies.ExecuteDeleteAsync(Token);db.StorePolicies.Add(new(){RealmId="1",PolicyJson=JsonSerializer.Serialize(new StorePolicy(DefaultPrice:"10"))});await db.SaveChangesAsync(Token);return(new(options),options);
 }
 private static PortalStoreItemRow Item(int id,string state="approved",string realm="1",int quality=4)
 {
  var t=new StoreTemplate(id,"Catalog item "+id.ToString("000"),4,4,quality,5,100+id,id%2==0?80:1,id%2==0?1:2,-1,0,0,0,0,0,0,1,1,0,"armor",[],Origins:state=="approved"?[new("raid",533,"Naxxramas")]:[]);
  return new(){RealmId=realm,ItemId=id,Name=t.Name,Category=t.Category,Slot=t.Slot,Quality=t.Quality,ItemLevel=t.ItemLevel,RequiredLevel=t.RequiredLevel,ClassMask=t.Classes,State=state,Source="Earlier raid loot",TemplateJson=JsonSerializer.Serialize(t)};
 }
 [Fact]public async Task StoreCatalogDefaultsToEpicQualityAndPagesWithoutForeignRealmRows()
 {
  var s=await Setup();await s.Store.ReplaceAsync("1",0,Enumerable.Range(1,61).Select(x=>Item(x,quality:x%8)).Concat([Item(101,"excluded"),Item(102,"review")]).ToArray(),"GM",DateTimeOffset.UtcNow.UtcTicks,Token);
  await s.Store.ReplaceAsync("2",0,[Item(999,realm:"2")],"GM",DateTimeOffset.UtcNow.UtcTicks,Token);
  var admin=await s.Store.AdministrationAsync("1",Token);Assert.False(admin.Policy.Enabled);Assert.Equal(30,admin.Total);Assert.Equal(30,admin.Approved);Assert.Equal(33,admin.Excluded);Assert.Equal(0,admin.Review);Assert.Equal(0,admin.Unpriced);
  await s.Store.SavePolicyAsync("1",new(true,"9007199254740993",Revision:admin.Policy.Revision),"GM",DateTimeOffset.UtcNow.UtcTicks,Token);
  var first=await s.Store.PageAsync(new("1",PageSize:20),false,null,null,Token);var second=await s.Store.PageAsync(new("1",Page:2,PageSize:20),false,null,null,Token);
  Assert.Equal(30,first.Total);Assert.Equal(2,first.Pages);Assert.Equal(20,first.Rows.Length);Assert.Empty(first.Rows.Select(x=>x.ItemId).Intersect(second.Rows.Select(x=>x.ItemId)));Assert.DoesNotContain(second.Rows,x=>x.RealmId!="1"||x.ItemId is 101 or 102 or 999);Assert.All(first.Rows,x=>Assert.Equal("9007199254740993",x.Price));
  var quality=await s.Store.PageAsync(new("1",Quality:7),false,null,null,Token);Assert.NotEmpty(quality.Rows);Assert.All(quality.Rows,x=>Assert.Equal(7,x.Quality));
  Assert.Equal(2,(await s.Store.PageAsync(new("1",Page:999),false,null,null,Token)).Page);
 }
 [Fact]public async Task StoreFiltersUseActualClassMaskLevelSlotAndLiteralCaseInsensitiveSearch()
 {
  var s=await Setup();var rows=Enumerable.Range(1,12).Select(x=>Item(x)).ToArray();rows[0].Name="MiXeD %_ literal";await s.Store.ReplaceAsync("1",0,rows,"GM",DateTimeOffset.UtcNow.UtcTicks,Token);
  var one=await s.Store.PageAsync(new("1",Search:"mixed %_"),false,null,null,Token);Assert.Equal(1,one.Total);Assert.Equal(1,Assert.Single(one.Rows).ItemId);
  var usable=await s.Store.PageAsync(new("1",Usable:true,Slot:"Chest"),false,1,2,Token);Assert.Equal(6,usable.Total);Assert.All(usable.Rows,x=>{Assert.True(x.RequiredLevel<=1);Assert.True((x.ClassMask&2)!=0);});
  Assert.Empty((await s.Store.PageAsync(new("1",MinItemLevel:200),false,null,null,Token)).Rows);
 }
 [Fact]public async Task StorePriceSortingIsNumericBeyondJavaScriptPrecisionAndFallbackPricesEveryAllowedItem()
 {
  var s=await Setup();await s.Store.ReplaceAsync("1",0,[Item(1),Item(2),Item(3)],"GM",DateTimeOffset.UtcNow.UtcTicks,Token);
  var admin=await s.Store.AdministrationAsync("1",Token);
  await s.Store.SaveItemAsync("1",new(1,admin.Policy.Revision,"9007199254740993"),"GM",DateTimeOffset.UtcNow.UtcTicks,Token);admin=await s.Store.AdministrationAsync("1",Token);
  await s.Store.SaveItemAsync("1",new(2,admin.Policy.Revision,"9"),"GM",DateTimeOffset.UtcNow.UtcTicks,Token);
  var sorted=await s.Store.PageAsync(new("1",Sort:"price"),false,null,null,Token);Assert.Equal(new[]{2,3,1},sorted.Rows.Select(x=>x.ItemId));Assert.Equal("10",sorted.Rows[1].Price);Assert.All(sorted.Rows,x=>Assert.True(MySqlStore.Product(x).CanBuy));
 }
 [Fact]public async Task StorePriceSourceAndDisableChangesAreVersionedAuditedAndPreservedOnIdenticalReimport()
 {
  var s=await Setup();await s.Store.ReplaceAsync("1",0,[Item(1,"review")],"GM",DateTimeOffset.UtcNow.UtcTicks,Token);var admin=await s.Store.AdministrationAsync("1",Token);
  await s.Store.SaveItemAsync("1",new(1,admin.Policy.Revision,"7",true,"Verified earlier raid alternative source."),"GM",DateTimeOffset.UtcNow.UtcTicks,Token);admin=await s.Store.AdministrationAsync("1",Token);
  Assert.Equal(0,admin.Approved);Assert.Empty((await s.Store.PageAsync(new("1"),false,null,null,Token)).Rows);
  await using(var formatting=Context(s.Options)){var saved=await formatting.StoreItems.SingleAsync(x=>x.RealmId=="1"&&x.ItemId==1,Token);saved.TemplateJson=JsonSerializer.Serialize(MySqlStore.Template(saved),new JsonSerializerOptions{WriteIndented=true});await formatting.SaveChangesAsync(Token);}
  await s.Store.ReplaceAsync("1",admin.Policy.Revision,[Item(1,"review")],"GM",DateTimeOffset.UtcNow.UtcTicks,Token);var current=await s.Store.ItemAsync("1",1,Token);
  Assert.Equal("7",current.Item!.PriceOverride);Assert.True(current.Item.Disabled);Assert.Equal("Verified earlier raid alternative source.",current.Item.SourceEvidence);Assert.False(current.Policy.Enabled);
  await using var db=Context(s.Options);Assert.Contains(await db.Audit.Where(x=>x.RealmId=="1"&&x.Action=="Store:Item:1").ToArrayAsync(Token),x=>x.Reason=="Verified earlier raid alternative source.");
 }
 [Fact]public async Task StoreConcurrentPolicyEditsDoNotLoseARevisionAndChangedTemplatesInvalidateManualSourceEvidence()
 {
  var s=await Setup();await s.Store.ReplaceAsync("1",0,[Item(1,"review")],"GM",DateTimeOffset.UtcNow.UtcTicks,Token);var admin=await s.Store.AdministrationAsync("1",Token);
  var edits=await Task.WhenAll(new[]{"7","9"}.Select(async price=>{try{await s.Store.SavePolicyAsync("1",new(DefaultPrice:price,Revision:admin.Policy.Revision),"GM",DateTimeOffset.UtcNow.UtcTicks,Token);return true;}catch(DemoException e){Assert.Equal(409,e.StatusCode);return false;}}));Assert.Single(edits,x=>x);
  admin=await s.Store.AdministrationAsync("1",Token);await s.Store.SaveItemAsync("1",new(1,admin.Policy.Revision,SourceEvidence:"Verified alternative source before the update."),"GM",DateTimeOffset.UtcNow.UtcTicks,Token);admin=await s.Store.AdministrationAsync("1",Token);
  var changed=Item(1,"review");changed.TemplateJson=JsonSerializer.Serialize(MySqlStore.Template(changed) with{ItemLevel=264});await s.Store.ReplaceAsync("1",admin.Policy.Revision,[changed],"GM",DateTimeOffset.UtcNow.UtcTicks,Token);
  var current=await s.Store.ItemAsync("1",1,Token);Assert.Equal("",current.Item!.SourceEvidence);Assert.Equal("review",MySqlStore.State(current.Item));
 }
 [Fact]public async Task LegacyStoreRowsAreFilteredBeforePagingAndManualEvidenceCannotOverrideContentRules()
 {
  var s=await Setup();await using(var db=Context(s.Options))
  {
   var rows=Enumerable.Range(1,8).Select(x=>Item(x,quality:x-1)).ToList();var test=Item(20);test.Name="QATest Sword";test.SourceEvidence="Manually approved source cannot permit this item.";rows.Add(test);
   foreach(var (id,flags,extra) in new[]{(21,16u,0u),(22,0u,2048u)}){var bad=Item(id);bad.TemplateJson=JsonSerializer.Serialize(MySqlStore.Template(bad) with{Flags=flags,FlagsExtra=extra});rows.Add(bad);}
   var real=Item(23);real.Name="Hatestrike";rows.Add(real);foreach(var row in rows){row.Price="10";}db.StoreItems.AddRange(rows);await db.SaveChangesAsync(Token);
  }
  foreach(var admin in new[]{false,true})
  {
   var page=await s.Store.PageAsync(new("1",PageSize:10),admin,null,null,Token);Assert.Equal(5,page.Total);Assert.Equal(1,page.Pages);Assert.Equal(new[]{5,6,7,8,23},page.Rows.Select(x=>x.ItemId).Order());
   Assert.Empty((await s.Store.PageAsync(new("1",Quality:3),admin,null,null,Token)).Rows);
  }
  var summary=await s.Store.AdministrationAsync("1",Token);Assert.Equal(5,summary.Total);
  foreach(var id in new[]{20,21,22})
  {
   var blocked=await s.Store.ItemAsync("1",id,Token);Assert.False(MySqlStore.Product(blocked.Item!).CanBuy);
   Assert.Equal(409,(await Assert.ThrowsAsync<DemoException>(()=>s.Store.SaveItemAsync("1",new(id,summary.Policy.Revision,"1",SourceEvidence:"A different source is documented here."),"GM",DateTimeOffset.UtcNow.UtcTicks,Token))).StatusCode);
  }
 }
 [Fact]public async Task StoreReimportRetainsConfigurableQualitiesAndAlwaysRejectsTestItems()
 {
  var s=await Setup();var good=Item(1);var bad=Item(2);bad.Name="TEST Armor";var obsolete=Item(3);obsolete.TemplateJson=JsonSerializer.Serialize(MySqlStore.Template(obsolete) with{Flags=16});
  await s.Store.ReplaceAsync("1",0,[good,bad,obsolete,Item(4,quality:3),Item(5,quality:5),Item(6,quality:7)],"GM",DateTimeOffset.UtcNow.UtcTicks,Token);
  Assert.Equal(3,(await s.Store.AdministrationAsync("1",Token)).Total);await using var db=Context(s.Options);Assert.Equal(new[]{1,4,5,6},await db.StoreItems.OrderBy(x=>x.ItemId).Select(x=>x.ItemId).ToArrayAsync(Token));
 }

}
