using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RealmPortal.Contracts;
using RealmPortal.Native.Persistence;
using RealmPortal.Native.Store;
using Xunit;
namespace RealmPortal.Native.Tests;
public sealed partial class StorePersistenceTests
{
 private static PortalStoreItemRow ReferenceItem(int id,int level,uint flags=0,string category="armor")
 {
  var row=Sourced(id,category:category);var template=MySqlStore.Template(row) with{ItemLevel=level,Flags=flags};row.ItemLevel=level;row.TemplateJson=JsonSerializer.Serialize(template);return row;
 }
 [Fact]public async Task ReferencePreviewIsBoundedReadOnlyAndMatchesAtomicSavedPricesAndPaging()
 {
  var s=await Setup();var rows=new[]{ReferenceItem(1,150),ReferenceItem(2,200),ReferenceItem(3,245),ReferenceItem(4,258,8),ReferenceItem(6,1,category:"mount")}.Concat(Enumerable.Range(100,25).Select(id=>ReferenceItem(id,300))).ToArray();
  await s.Store.ReplaceAsync("1",0,rows,"GM",0,Token);await s.Store.ReplaceAsync("2",0,[Item(999,realm:"2")],"GM",0,Token);
  var current=await s.Store.AdministrationAsync("1",Token);var policy=current.Policy with{Enabled=true,Rules=[new("gear","Reference gear",Categories:["weapon","armor"],PriceMode:StoreRelativePricing.Mode,Value:"10"),StoreTaxonomy.DefaultRule with{Id="other",Categories=["container","mount","companion"]}]};
  await using var db=Context(s.Options);var audit=await db.Audit.CountAsync(Token);var preview=await s.Store.PreviewAsync("1",policy,Token);
  Assert.Equal(30,preview.Included);Assert.Equal(27,preview.Increased);Assert.Equal(1,preview.Decreased);Assert.Equal(2,preview.Unchanged);Assert.Equal(0,preview.Added);Assert.Equal(0,preview.Removed);Assert.Equal(0,preview.Overrides);Assert.Equal(12,preview.PriceChanges!.Length);
  var heroic=Assert.Single(preview.PriceChanges,x=>x.Product.ItemId==4);Assert.Equal("10",heroic.PreviousPrice);Assert.Equal("15",heroic.Product.Price);Assert.True(heroic.Product.IsHeroic);
  Assert.Equal(audit,await db.Audit.CountAsync(Token));Assert.All(await db.StoreItems.Where(x=>x.RealmId=="1").ToArrayAsync(Token),x=>Assert.Equal("10",x.Price));Assert.Equal(current.Policy.Revision,(await s.Store.AdministrationAsync("1",Token)).Policy.Revision);
  var global=await s.Store.PreviewAsync("1",policy,Token,["mount"]);Assert.Equal(1,global.Included);Assert.Equal(1,global.Unchanged);Assert.Equal(6,Assert.Single(global.PriceChanges!).Product.ItemId);
  await s.Store.SavePolicyAsync("1",policy,"GM",1,Token);var after=await s.Store.AdministrationAsync("1",Token);Assert.Equal(current.Policy.Revision+1,after.Policy.Revision);Assert.Equal(audit+1,await db.Audit.CountAsync(Token));
  var first=await s.Store.PageAsync(new("1",Sort:"price",PageSize:10),false,null,null,Token);var next=await s.Store.PageAsync(new("1",Sort:"price",Page:2,PageSize:10),false,null,null,Token);
  Assert.Equal(30,first.Total);Assert.Equal(3,first.Pages);Assert.Equal("8",first.Rows[0].Price);Assert.Equal(1,first.Rows[0].ItemId);Assert.Empty(first.Rows.Select(x=>x.ItemId).Intersect(next.Rows.Select(x=>x.ItemId)));Assert.DoesNotContain(first.Rows,x=>x.RealmId!="1");
  var items=await s.Store.ItemsAsync("1",[1,2,3,4,6],Token);Assert.Equal("8",items.Items[1].Price);Assert.Equal("10",items.Items[2].Price);Assert.Equal("12",items.Items[3].Price);Assert.Equal("15",items.Items[4].Price);Assert.Equal("10",items.Items[6].Price);
  foreach(var change in preview.PriceChanges)Assert.Equal(change.Product.Price,(await s.Store.ItemAsync("1",change.Product.ItemId,Token)).Item!.Price);
  Assert.Equal(409,(await Assert.ThrowsAsync<DemoException>(()=>s.Store.PreviewAsync("1",policy,Token))).StatusCode);Assert.Equal(409,(await Assert.ThrowsAsync<DemoException>(()=>s.Store.SavePolicyAsync("1",policy,"GM",0,Token))).StatusCode);
 }
 [Fact]public async Task ReferencePreviewSeparatesOfferChangesAndPreservesExplicitItemPrices()
 {
  var s=await Setup();await s.Store.ReplaceAsync("1",0,[ReferenceItem(1,150),ReferenceItem(2,200),Sourced(3,2,"container",2)],"GM",0,Token);var state=await s.Store.AdministrationAsync("1",Token);await s.Store.SaveItemAsync("1",new(2,state.Policy.Revision,"7"),"GM",0,Token);state=await s.Store.AdministrationAsync("1",Token);
  var policy=state.Policy with{Rules=[new("gear","Selected",Categories:["armor"],ItemIds:[2],PriceMode:StoreRelativePricing.Mode,Value:"10"),new("bags","Bags",Categories:["container"],Qualities:[2],PriceMode:"fixed",Value:"3")]};
  var preview=await s.Store.PreviewAsync("1",policy,Token);Assert.Equal(2,preview.Included);Assert.Equal(1,preview.Removed);Assert.Equal(1,preview.Added);Assert.Equal(1,preview.Unchanged);Assert.Equal(1,preview.Overrides);Assert.Equal(0,preview.Increased);Assert.Equal(0,preview.Decreased);
  Assert.Equal("7",Assert.Single(preview.PriceChanges!,x=>x.Product.ItemId==2).Product.Price);Assert.Null(Assert.Single(preview.PriceChanges!,x=>x.Product.ItemId==3).PreviousPrice);
 }
}
