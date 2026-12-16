using RealmPortal.Native.Store;
using RealmPortal.Contracts;
using Xunit;

namespace RealmPortal.Native.Tests;
public sealed class StoreSourceTests
{
 [Fact]public void StoreTemplateCanRoundTripAndItsFingerprintBindsRestrictions()
 {
  var template=new StoreTemplate(1,"Unicode á item",4,4,4,5,264,80,-1,-1,0,0,0,0,0,0,1,1,0,"armor",[]);
  var json=System.Text.Json.JsonSerializer.Serialize(template);var reloaded=System.Text.Json.JsonSerializer.Deserialize<StoreTemplate>(json)!;
  Assert.Equal(template.Fingerprint,reloaded.Fingerprint);Assert.NotEqual(template.Fingerprint,(template with{RequiredSpell=123}).Fingerprint);Assert.NotEqual(template.Fingerprint,(template with{MaxCount=1}).Fingerprint);
 }
 [Fact]public void EarlierRaidAndDungeonAlternativeAdmitsItemEvenWhenItAlsoDropsInIcc()
 {
  var actual=StoreSources.Resolve([new("item:1",[],"ToC"),new("item:1",[],"ICC",true)]);
  Assert.Equal(new StoreSourceResult("approved","ToC"),actual["item:1"]);
 }
 [Fact]public void IccTokenCannotBecomeAvailableJustBecauseItsVendorIsOutsideIcc()
 {
  var actual=StoreSources.Resolve([new("vendor:1",[],"Dalaran"),new("item:token",[],"ICC",true),new("item:gear",["vendor:1","item:token"],"Vendor")]);
  Assert.Equal("excluded",actual["item:token"].State);Assert.Equal("excluded",actual["item:gear"].State);
 }
 [Fact]public void CraftingNeedsEveryReagentButOneValidAlternativeIsEnough()
 {
  var actual=StoreSources.Resolve([new("item:ore",[],"Mining"),new("spell:recipe",[],"Trainer"),new("item:gear",["spell:recipe","item:ore","item:icc"],"Crafting"),new("item:gear",["item:ore","item:ore"],"Quest")]);
  Assert.Equal(new StoreSourceResult("approved","Quest"),actual["item:gear"]);
 }
 [Fact]public void ASourceCycleWithoutAnEntryPointIsReviewNotInventedProof()
 {
  var actual=StoreSources.Resolve([new("item:1",["item:2"],"A"),new("item:2",["item:1"],"B")]);
  Assert.All(actual.Values,x=>Assert.Equal("review",x.State));
 }
 [Fact]public void HighItemLevelIsNotAnIccExclusionAndLowLevelIsNotProof()
 {
  var actual=StoreSources.Resolve([new("item:high",[],"Emblem of Frost vendor"),new("item:low",["unknown-source"],"Unknown")]);
  Assert.Equal("approved",actual["item:high"].State);Assert.Equal("review",actual["item:low"].State);
 }
 [Fact]public void StorePricesAreExactAndMissingTariffsAreNotFreeItems()
 {
  var item=new StoreTemplate(1,"Item",4,4,4,5,264,80,-1,-1,0,0,0,0,0,0,1,1,0,"armor",[new(10,0,false),new(0,20,false)]);
  Assert.Null(StorePricing.Price(item,new()));
  Assert.Equal("90071992547409930",StorePricing.Price(item,new(TriumphPrice:"9007199254740993")));
  Assert.Equal("40",StorePricing.Price(item,new(TriumphPrice:"5",FrostPrice:"2")));
  Assert.Equal("7",StorePricing.Price(item,new(DefaultPrice:"1"),"7"));
 }
 [Theory][InlineData("-1")][InlineData("1.5")][InlineData("01")][InlineData("")][InlineData("1e3")]
 public void InvalidStoreAmountsCannotBecomePrices(string value)=>Assert.Throws<DemoException>(()=>StorePricing.Amount(value));
 [Fact]public void UnboundedOrInvalidStoreQueriesAreRejected()
 {
  Assert.Throws<DemoException>(()=>StorePricing.Validate(new StoreQuery("1",PageSize:1000)));
  Assert.Throws<DemoException>(()=>StorePricing.Validate(new StoreQuery("1",MinItemLevel:250,MaxItemLevel:100)));
  Assert.Throws<DemoException>(()=>StorePricing.Validate(new StoreQuery("1",State:"review")));
 }
 [Fact] public void ConditionalReferenceRequiresReviewAndApprovedReferencesKeepTheirReadableOrigin()
 {
  var rows=StoreSources.Resolve([new("boss",[],"Loot · Kel’Thuzad"),new("ref",["boss"],""),new("item:1",["ref"],""),new("guarded",["boss","unresolved-condition"],""),new("item:2",["guarded"],"")]);
  Assert.Equal(new StoreSourceResult("approved","Loot · Kel’Thuzad"),rows["item:1"]);Assert.Equal("review",rows["item:2"].State);
 }

}
