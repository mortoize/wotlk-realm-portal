using RealmPortal.Contracts;
using RealmPortal.Native.Store;
using Xunit;
namespace RealmPortal.Native.Tests;

public sealed class StoreReferencePricingTests
{
 private static StoreRule Rule=>new("relative","Gear",Categories:["weapon","armor"],PriceMode:StoreRelativePricing.Mode,Value:"10");
 private static StoreTemplate Item=>new(47059,"Solace of the Defeated",4,0,4,12,258,80,-1,-1,0,0,0,0,0,0,1,1,0,"armor",[],Flags:8,Origins:[new("raid",649)]);
 private static string? Price(int level,bool heroic)=>StoreRuleEngine.Evaluate(Item with{ItemLevel=level,Flags=heroic?8u:0u},new(DefaultPrice:"10",Rules:[Rule])).Price;
 [Theory]
 [InlineData(100,"5","6")][InlineData(150,"8","9")][InlineData(187,"9","11")][InlineData(200,"10","12")]
 [InlineData(213,"11","13")][InlineData(226,"11","14")][InlineData(232,"12","14")][InlineData(245,"12","15")][InlineData(258,"13","15")]
 public void ReferencePricesScaleBothDirectionsAndRoundOnlyAfterHeroic(int level,string normal,string heroic)
 {Assert.Equal(normal,Price(level,false));Assert.Equal(heroic,Price(level,true));}
 [Fact]public void ReferenceFloorZeroLevelAndLargeIntegersRemainExact()
 {
  Assert.Equal("1",StoreRelativePricing.Price(Rule with{Value="1"},1,true));Assert.Equal("10",Price(0,false));Assert.Equal("12",Price(0,true));
  Assert.Equal("10808639105689192",StoreRelativePricing.Price(Rule with{Value="9007199254740993"},200,true));
  Assert.Equal("10",StoreRelativePricing.Price(Rule with{HeroicBonusPercent=0},200,true));Assert.Equal("20",StoreRelativePricing.Price(Rule with{ReferenceItemLevel=100},200,false));
 }
 [Fact]public void ReferencePricesAreMonotonicAndHeroicComesOnlyFromNativeFlag()
 {
  var last=0;for(var level=1;level<=999;level++){var value=int.Parse(Price(level,false)!);Assert.True(value>=last);last=value;}
  var dungeon=Item with{ItemLevel=200,Flags=0,Name="Heroic named fixture",Origins=[new("dungeon",650,"Heroic dungeon")]};
  Assert.Equal("10",StoreRuleEngine.Evaluate(dungeon,new(DefaultPrice:"10",Rules:[Rule])).Price);
  Assert.Equal("12",StoreRuleEngine.Evaluate(dungeon with{Flags=8},new(DefaultPrice:"10",Rules:[Rule])).Price);
 }
 [Fact]public void ReferenceModeIgnoresEmblemCostButPreservesSourceAndExplicitOverrides()
 {
  var item=Item with{ItemLevel=200,Flags=0,Costs=[new(99,0,false)],Origins=[new("eot",Triumph:99)]};var policy=new StorePolicy(DefaultPrice:"10",TriumphPrice:"5",Rules:[Rule]);
  Assert.Equal("10",StoreRuleEngine.Evaluate(item,policy).Price);Assert.Equal("7",StoreRuleEngine.Evaluate(item,policy,"7").Price);
  Assert.False(StoreRuleEngine.Evaluate(item with{Origins=[]},policy,"7").Included);
  Assert.False(StoreRuleEngine.Evaluate(item with{Flags=16},policy,"7").Included);
 }
 [Theory][InlineData("fixed","7","7")][InlineData("ilvl","2","400")][InlineData("ilvl-step","3","10")][InlineData("inherit","0","10")]
 public void ExistingPriceModesKeepTheirMeaningForHeroicItems(string mode,string value,string expected)
 {Assert.Equal(expected,StoreRuleEngine.Evaluate(Item with{ItemLevel=200},new(DefaultPrice:"10",Rules:[Rule with{PriceMode=mode,Value=value}])).Price);}
 [Fact]public void ReferenceValidationRejectsInvalidConfigurationAndOversizedComputedPrices()
 {
  foreach(var rule in new[]{Rule with{ReferenceItemLevel=0},Rule with{HeroicBonusPercent=-1},Rule with{HeroicBonusPercent=1001},Rule with{Value="0"},Rule with{Value=new string('9',60),ReferenceItemLevel=1}})
   Assert.Throws<DemoException>(()=>StorePricing.Validate(new(Rules:[rule])));
  Assert.Throws<DemoException>(()=>StoreRelativePricing.Price(Rule,-1,false));Assert.Throws<DemoException>(()=>StoreRelativePricing.Price(Rule,1000,false));
  StorePricing.Validate(new(Rules:[Rule with{HeroicBonusPercent=1000,ReferenceItemLevel=1}]));
  Assert.Equal("109890",StoreRelativePricing.Price(Rule with{HeroicBonusPercent=1000,ReferenceItemLevel=1},999,true));
  foreach(var reference in new[]{-1,0,1000})Assert.Throws<DemoException>(()=>StoreRelativePricing.Price(Rule with{ReferenceItemLevel=reference},200,false));
 }
 [Fact]public void SetsSumRoundedUnitPricesWithoutApplyingHeroicTwice()
 {Assert.Equal("42",StoreSetRules.Price(new("set","Mixed",Lines:[new(1,1),new(2,2)]),new Dictionary<int,string?>{{1,Price(245,false)},{2,Price(258,true)}}));}
}
