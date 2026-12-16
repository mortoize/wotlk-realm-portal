using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RealmPortal.Contracts;
using RealmPortal.Native.Persistence;
using RealmPortal.Native.Store;
using Xunit;
namespace RealmPortal.Native.Tests;
public sealed partial class StorePersistenceTests
{
 private static PortalStoreItemRow Sourced(int id,int quality=4,string category="armor",int sub=4,StoreOrigin[]? origins=null)
 {
  var row=Item(id,quality:quality);var t=MySqlStore.Template(row) with{Category=category,Subclass=sub,Origins=origins??[new("raid",533,"Naxxramas")]};row.Category=category;row.TemplateJson=JsonSerializer.Serialize(t);return row;
 }
 [Fact]public async Task ConfigurableCatalogPersistsGreenContainerRulesAndPreviewNeverWrites()
 {
  var s=await Setup();await s.Store.ReplaceAsync("1",0,[Sourced(1),Sourced(2,2,"container",2),Sourced(3,2,"container",1),Sourced(4,4,origins:[new("vendor",Triumph:10)])],"GM",DateTimeOffset.UtcNow.UtcTicks,Token);
  var admin=await s.Store.AdministrationAsync("1",Token);Assert.Equal(2,admin.Total);Assert.Equal(2,admin.Included);
  var rules=new[]{new StoreRule("green","Herb Bags",Categories:["container"],Qualities:[2],Taxa:["container:2"],MinItemLevel:100,MaxItemLevel:200,Sources:["raid"],MapIds:[533],PriceMode:"fixed",Value:"7")};var policy=admin.Policy with{Enabled=true,DefaultPrice="10",Rules=rules};
  await using(var db=Context(s.Options)){var before=await db.Audit.CountAsync(Token);var preview=await s.Store.PreviewAsync("1",policy,Token);Assert.Equal(1,preview.Included);Assert.Equal(1,preview.Priced);Assert.Equal(before,await db.Audit.CountAsync(Token));Assert.Equal(admin.Policy.Revision,(await s.Store.AdministrationAsync("1",Token)).Policy.Revision);}
  await s.Store.SavePolicyAsync("1",policy,"GM",DateTimeOffset.UtcNow.UtcTicks,Token);
  var page=await s.Store.PageAsync(new("1",Taxon:"container:2",Quality:2,Source:"raid"),false,null,null,Token);var row=Assert.Single(page.Rows);Assert.Equal(2,row.ItemId);Assert.Equal("7",row.Price);Assert.Equal("Herb Bags",row.PriceRule);
  Assert.Empty((await s.Store.PageAsync(new("1",Taxon:"container:1"),false,null,null,Token)).Rows);Assert.Equal(0,(await s.Store.PageAsync(new("1",State:"omitted"),true,null,null,Token)).Total);
  Assert.Empty((await s.Store.PageAsync(new("1",Source:"eot"),true,null,null,Token)).Rows);
  Assert.Equal(2,Assert.Single((await s.Store.PageAsync(new("1",Search:"2"),false,null,null,Token)).Rows).ItemId);
 }
 [Fact]public async Task StoreSetsAreRealmScopedVersionedAuditedAndPreservedAcrossCatalogRefresh()
 {
  var s=await Setup();await s.Store.ReplaceAsync("1",0,[Sourced(1),Sourced(2)],"GM",DateTimeOffset.UtcNow.UtcTicks,Token);var admin=await s.Store.AdministrationAsync("1",Token);await s.Store.SavePolicyAsync("1",admin.Policy with{DefaultPrice="10"},"GM",DateTimeOffset.UtcNow.UtcTicks,Token);
  var input=new StoreSetDefinition(Guid.NewGuid().ToString("N"),"MiXeD %_ set",Enabled:true,Lines:[new(1),new(2)]);var saved=await s.Store.SaveSetAsync("1",input,"GM",DateTimeOffset.UtcNow.UtcTicks,Token);Assert.Equal(1,saved.Revision);
  Assert.Equal(saved,(await s.Store.SetAsync("1",input.Id,Token)) with{Lines=saved.Lines});Assert.Empty((await s.Store.SetsAsync(new("2"),true,Token)).Rows);
  Assert.Single((await s.Store.SetsAsync(new("1",Search:"mixed %_"),false,Token)).Rows);Assert.Empty((await s.Store.SetsAsync(new("1",Search:"missing"),false,Token)).Rows);
  Assert.Equal(409,(await Assert.ThrowsAsync<DemoException>(()=>s.Store.SaveSetAsync("1",input,"GM",0,Token))).StatusCode);
  admin=await s.Store.AdministrationAsync("1",Token);await s.Store.ReplaceAsync("1",admin.Policy.Revision,[Sourced(1),Sourced(2)],"GM",DateTimeOffset.UtcNow.UtcTicks,Token);Assert.Equal(1,(await s.Store.SetAsync("1",input.Id,Token)).Revision);
  saved=await s.Store.SaveSetAsync("1",saved with{Enabled=false,PriceOverride="9"},"GM",0,Token);Assert.Equal(2,saved.Revision);Assert.Empty((await s.Store.SetsAsync(new("1"),false,Token)).Rows);Assert.Single((await s.Store.SetsAsync(new("1"),true,Token)).Rows);
  Assert.Equal(409,(await Assert.ThrowsAsync<DemoException>(()=>s.Store.DeleteSetAsync("1",new(input.Id,1),"GM",0,Token))).StatusCode);await s.Store.DeleteSetAsync("1",new(input.Id,2),"GM",0,Token);
  Assert.Equal(404,(await Assert.ThrowsAsync<DemoException>(()=>s.Store.SetAsync("1",input.Id,Token))).StatusCode);await using var db=Context(s.Options);Assert.Contains(await db.Audit.ToArrayAsync(Token),x=>x.Action=="Store:Set:Delete"&&x.Result==input.Id);
 }
 [Fact]public async Task SetActivationRejectsMissingBlockedAndUnapprovedMembers()
 {
  var s=await Setup();await s.Store.ReplaceAsync("1",0,[Sourced(1),Item(2,"review")],"GM",DateTimeOffset.UtcNow.UtcTicks,Token);
  var set=new StoreSetDefinition(Guid.NewGuid().ToString("N"),"Set",Enabled:true,Lines:[new(99)]);await Assert.ThrowsAsync<DemoException>(()=>s.Store.SaveSetAsync("1",set,"GM",0,Token));await Assert.ThrowsAsync<DemoException>(()=>s.Store.SaveSetAsync("1",set with{Lines=[new(2)]},"GM",0,Token));
  var draft=await s.Store.SaveSetAsync("1",set with{Enabled=false,Lines=[new(2)]},"GM",0,Token);Assert.False(draft.Enabled);Assert.Equal(1,draft.Revision);
 }
 [Fact]public async Task AdminAndPlayerCatalogsExcludeBlueUnknownAndDisabledBeforeCountingAndWidenAutomatically()
 {
  var s=await Setup();var rows=Enumerable.Range(1,25).Select(n=>Sourced(n,n<=12?4:3)).Concat([Item(30,"review"),Sourced(31)]).ToArray();
  await s.Store.ReplaceAsync("1",0,rows,"GM",0,Token);var current=await s.Store.AdministrationAsync("1",Token);
  await s.Store.SaveItemAsync("1",new(31,current.Policy.Revision,"7",true),"GM",0,Token);
  current=await s.Store.AdministrationAsync("1",Token);
  await s.Store.SaveItemAsync("1",new(30,current.Policy.Revision,"7",SourceEvidence:"A legacy free text approval is never native evidence."),"GM",0,Token);
  foreach(var admin in new[]{false,true})
  {
   var page=await s.Store.PageAsync(new("1",PageSize:10),admin,null,null,Token);Assert.Equal(12,page.Total);Assert.Equal(2,page.Pages);Assert.All(page.Rows,x=>Assert.Equal(4,x.Quality));
   Assert.Empty((await s.Store.PageAsync(new("1",Quality:3),admin,null,null,Token)).Rows);
   Assert.Empty((await s.Store.PageAsync(new("1",Search:"030"),admin,null,null,Token)).Rows);
   var global=await s.Store.PageAsync(new("1"),admin,null,null,Token,allowedCategories:["weapon"]);Assert.Equal(0,global.Total);
   foreach(var state in new[]{"review","excluded","unpriced","omitted"})if(admin)Assert.Empty((await s.Store.PageAsync(new("1",State:state),true,null,null,Token)).Rows);
  }
  current=await s.Store.AdministrationAsync("1",Token);await s.Store.SavePolicyAsync("1",current.Policy with{Rules=[StoreTaxonomy.DefaultRule with{Qualities=[3,4]}]},"GM",0,Token);
  foreach(var admin in new[]{false,true}){var page=await s.Store.PageAsync(new("1",PageSize:50),admin,null,null,Token);Assert.Equal(25,page.Total);Assert.All(page.Rows,x=>Assert.Equal("10",x.Price));Assert.DoesNotContain(page.Rows,x=>x.ItemId is 30 or 31);}
  await using var db=Context(s.Options);Assert.Equal(27,await db.StoreItems.CountAsync(Token));var preserved=await db.StoreItems.SingleAsync(x=>x.ItemId==30,Token);Assert.Equal("7",preserved.PriceOverride);Assert.NotEmpty(preserved.SourceEvidence);
 }

 [Fact]public async Task AutomaticCatalogRefreshPreservesActiveStoreAndRepricesWithoutReview()
 {
  var s=await Setup();await s.Store.ReplaceAsync("1",0,[Sourced(1)],"GM",0,Token);var current=await s.Store.AdministrationAsync("1",Token);
  await s.Store.SavePolicyAsync("1",current.Policy with{Enabled=true,DefaultPrice="10",TriumphPrice="2"},"GM",0,Token);current=await s.Store.AdministrationAsync("1",Token);
  await s.Store.ReplaceAsync("1",current.Policy.Revision,[Sourced(1),Sourced(2,origins:[new("vendor",Triumph:50)]),Sourced(3,3)],"GM",0,Token);
  current=await s.Store.AdministrationAsync("1",Token);Assert.True(current.Policy.Enabled);Assert.Equal(2,current.Included);Assert.Equal("100",(await s.Store.ItemAsync("1",2,Token)).Item!.Price);
 }

}
