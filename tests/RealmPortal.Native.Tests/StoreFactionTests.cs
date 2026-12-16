using System.Text.Json;
using RealmPortal.Native.Persistence;
using RealmPortal.Native.Store;
using Xunit;
namespace RealmPortal.Native.Tests;
public sealed class StoreFactionTests
{
 [Fact]public void NativeFactionFlagsAllowEveryMatchingWotlkRaceAndDenyTheOppositeTeam()
 {
  foreach(var race in new[]{1,3,4,7,11}){Assert.True(StoreFaction.Allows(2,-1,race));Assert.False(StoreFaction.Allows(1,-1,race));}
  foreach(var race in new[]{2,5,6,8,10}){Assert.True(StoreFaction.Allows(1,-1,race));Assert.False(StoreFaction.Allows(2,-1,race));}
  foreach(var race in new[]{0,9,12,32,-1})Assert.False(StoreFaction.Allows(0,-1,race));
  Assert.Equal("Alliance",StoreFaction.Label(2,-1));Assert.Equal("Horde",StoreFaction.Label(1,-1));Assert.Equal("",StoreFaction.Label(0,-1));
 }
 [Fact]public void RaceMasksAndFactionFlagsIntersectWithoutInventingAccess()
 {
  Assert.Equal("Alliance",StoreFaction.Label(0,1101));Assert.Equal("Horde",StoreFaction.Label(0,690));Assert.Equal("",StoreFaction.Label(0,1791));
  Assert.True(StoreFaction.Allows(2,1,1));Assert.False(StoreFaction.Allows(2,1,3));Assert.False(StoreFaction.Allows(1,1101,2));
  Assert.Equal("Unavailable",StoreFaction.Label(1,1101));Assert.Equal("Unavailable",StoreFaction.Label(3,-1));Assert.False(StoreFaction.Allows(3,-1,1));Assert.False(StoreFaction.Allows(3,-1,2));
  Assert.True(StoreFaction.Allows(0,-1,1));Assert.True(StoreFaction.Allows(0,-1,2));
 }
 [Fact]public void StoreProductsExposeCanonicalFactionFromNativeTemplateFlags()
 {
  var template=new StoreTemplate(47059,"Solace of the Defeated",4,0,4,12,258,80,-1,-1,0,0,0,0,0,1,1,1,0,"armor",[],Flags:8,FlagsExtra:2,Origins:[new("raid",649)]);
  var row=new PortalStoreItemRow{ItemId=47059,Name=template.Name,Category="armor",Quality=4,ItemLevel=258,Included=true,Price="15",State="approved",TemplateJson=JsonSerializer.Serialize(template)};
  var product=MySqlStore.Product(row);Assert.Equal("Alliance",product.Faction);Assert.True(product.IsHeroic);Assert.True(product.CanBuy);Assert.Equal("15",product.Price);
  row.TemplateJson=JsonSerializer.Serialize(template with{FlagsExtra=1});Assert.Equal("Horde",MySqlStore.Product(row).Faction);
 }
}
