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
  var admin=await s.Store.AdministrationAsync("1",Token);Assert.Equal(4,admin.Total);Assert.Equal(2,admin.Included);
  var rules=new[]{new StoreRule("green","Herb Bags",Categories:["container"],Qualities:[2],Taxa:["container:2"],MinItemLevel:100,MaxItemLevel:200,Sources:["raid"],MapIds:[533],PriceMode:"fixed",Value:"7")};var policy=admin.Policy with{Enabled=true,Rules=rules};
  await using(var db=Context(s.Options)){var before=await db.Audit.CountAsync(Token);var preview=await s.Store.PreviewAsync("1",policy,Token);Assert.Equal(1,preview.Included);Assert.Equal(1,preview.Priced);Assert.Equal(before,await db.Audit.CountAsync(Token));Assert.Equal(admin.Policy.Revision,(await s.Store.AdministrationAsync("1",Token)).Policy.Revision);}
  await s.Store.SavePolicyAsync("1",policy,"GM",DateTimeOffset.UtcNow.UtcTicks,Token);
  var page=await s.Store.PageAsync(new("1",Taxon:"container:2",Quality:2,Source:"raid"),false,null,null,Token);var row=Assert.Single(page.Rows);Assert.Equal(2,row.ItemId);Assert.Equal("7",row.Price);Assert.Equal("Herb Bags",row.PriceRule);
  Assert.Empty((await s.Store.PageAsync(new("1",Taxon:"container:1"),false,null,null,Token)).Rows);Assert.Equal(3,(await s.Store.PageAsync(new("1",State:"omitted"),true,null,null,Token)).Total);
  Assert.Single((await s.Store.PageAsync(new("1",Source:"eot"),true,null,null,Token)).Rows);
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
}
