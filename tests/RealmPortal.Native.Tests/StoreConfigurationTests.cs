using System.Text.Json;
using RealmPortal.Contracts;
using RealmPortal.Native.Store;
using Xunit;
namespace RealmPortal.Native.Tests;
public sealed class StoreConfigurationTests
{
 private static StoreTemplate Item=>new(1,"A real item",4,4,4,5,200,80,-1,-1,0,0,0,0,0,0,1,1,0,"armor",[],Origins:[new("raid",533,"Naxxramas")]);
 private static StoreRule Rule=>new("rule","Raid",Categories:["armor"],Qualities:[4],Sources:["raid"],PriceMode:"fixed",Value:"10");
 private static StoreDecision Decide(StoreTemplate t,params StoreRule[] r)=>StoreRuleEngine.Evaluate(t,new(Rules:r));
 [Fact]public void FirstEnabledMatchingRuleControlsInclusionAndItemOverrideControlsPrice()
 {
  var block=Rule with{Id="deny",Include=false};Assert.False(Decide(Item,block,Rule).Included);
  Assert.Equal("10",Decide(Item,block with{Enabled=false},Rule).Price);
  Assert.Equal("7",StoreRuleEngine.Evaluate(Item,new(Rules:[Rule]),"7").Price);
  Assert.False(StoreRuleEngine.Evaluate(Item,new(Rules:[block]),"7").Included);
  Assert.False(Decide(Item).Included);
 }
 [Theory][InlineData(149,false)][InlineData(150,true)][InlineData(250,true)][InlineData(251,false)]
 public void ItemLevelRangeIncludesBothConfiguredBoundaries(int level,bool included)=>Assert.Equal(included,Decide(Item with{ItemLevel=level},Rule with{MinItemLevel=150,MaxItemLevel=250}).Included);
 [Fact]public void QualityCategorySubtypeMapAndItemCriteriaAreAllRequired()
 {
  var rule=Rule with{Categories=["container"],Qualities=[2],Taxa=["container:2"],MapIds=[571],ItemIds=[55],Slots=["Bag"]};
  var item=Item with{ItemId=55,Class=1,Subclass=2,Category="container",Quality=2,InventoryType=18,Origins=[new("raid",571)]};Assert.True(Decide(item,rule).Included);
  foreach(var changed in new[]{item with{ItemId=56},item with{Quality=4},item with{Subclass=1},item with{Category="armor"},item with{InventoryType=5},item with{Origins=[new("raid",533)]},item with{Origins=[new("dungeon",571)]}})Assert.False(Decide(changed,rule).Included);
  Assert.False(StoreRuleEngine.Evaluate(item,new(DefaultPrice:"1")).Included);
 }
 [Theory][InlineData("TEST Sword",0u,0u)][InlineData("Real Sword",16u,0u)][InlineData("Real Sword",0u,2048u)]
 public void ConfigurableRulesAndManualSourceNeverPermitTestOrInternalItems(string name,uint flags,uint extra)=>Assert.False(StoreRuleEngine.Evaluate(Item with{Name=name,Flags=flags,FlagsExtra=extra},new(Rules:[Rule]),"1","Verified alternate raid source").Included);
 [Fact]public void VendorConversionUsesReachableCostBuyCountAndRoundsUp()
 {
  var t=Item with{BuyCount=5,Origins=[new("vendor",Copper:"10001"),new("vendor",Copper:"1",OtherCost:true)]};var r=Rule with{Sources=["vendor"],PriceMode="vendor",Value="1000"};Assert.Equal("3",Decide(t,r).Price);
  Assert.Null(Decide(t with{Origins=[new("vendor",Copper:"0")]},r).Price);Assert.Null(Decide(t,r with{Value="0"}).Price);
 }
 [Fact]public void EmblemAndItemLevelPricesUseExactIntegersAndRequireMatchingSources()
 {
  var t=Item with{Origins=[new("vendor",Triumph:10),new("eof",Frost:2)]};
  Assert.Equal("90071992547409930",Decide(t,Rule with{Sources=["eot"],PriceMode="eot",Value="9007199254740993"}).Price);
  Assert.Equal("6",Decide(t,Rule with{Sources=["eof"],PriceMode="eof",Value="3"}).Price);
  Assert.Null(Decide(t with{Origins=[new("eot",Triumph:10,Frost:1)]},Rule with{Sources=["eot"],PriceMode="eot",Value="2"}).Price);
  Assert.Equal("400",Decide(Item,Rule with{PriceMode="ilvl",Value="2"}).Price);
  Assert.Null(Decide(Item,Rule with{PriceMode="fixed",Value="0"}).Price);
 }
 [Fact]public void MissingAutomaticOriginIsExcludedEvenWithLegacyPolicyAndManualEvidence()
 {
  var unknown=Item with{Origins=null};
  Assert.False(StoreRuleEngine.Evaluate(unknown,new(DefaultPrice:"5")).Included);
  Assert.False(StoreRuleEngine.Evaluate(unknown,new(DefaultPrice:"5",Rules:[Rule]),"7","Verified alternate source").Included);
  Assert.False(StoreRuleEngine.Evaluate(Item,new(DefaultPrice:"5",Rules:[Rule with{Sources=["manual"]}]),evidence:"Verified alternate source").Included);
  Assert.True(StoreRuleEngine.Evaluate(Item,new(DefaultPrice:"5",Rules:[Rule])).Included);
 }
 [Fact]public void AutomaticEmblemPriceUsesSpecificReachableCostsBeforeBaseFallback()
 {
  var policy=new StorePolicy(DefaultPrice:"10",TriumphPrice:"2",FrostPrice:"5");
  var emblem=Item with{Origins=[new("vendor",Triumph:50),new("vendor",Frost:30)]};
  Assert.Equal("100",StoreRuleEngine.Evaluate(emblem,policy).Price);
  Assert.Equal("10",StoreRuleEngine.Evaluate(Item,policy).Price);
  Assert.Equal("10",StoreRuleEngine.Evaluate(emblem,policy with{TriumphPrice="0",FrostPrice="0"}).Price);
  Assert.Equal("10",StoreRuleEngine.Evaluate(emblem with{Origins=[new("vendor",Triumph:50,OtherCost:true)]},policy).Price);
  Assert.False(StoreRuleEngine.Evaluate(emblem,policy with{Rules=[Rule with{Sources=["raid"],PriceMode="inherit"}]}).Included);
 }
 [Theory][InlineData("fixed")][InlineData("ilvl")][InlineData("vendor")][InlineData("eot")][InlineData("eof")]
 public void EveryUnavailablePricingReferenceFallsBackToConfiguredBase(string mode)
 {
  var rule=Rule with{PriceMode=mode,Value="0"};var policy=new StorePolicy(DefaultPrice:"9007199254740993",Rules:[rule]);
  Assert.Equal("9007199254740993",StoreRuleEngine.Evaluate(Item,policy).Price);
  if(mode is "vendor" or "eot" or "eof")Assert.Equal("9007199254740993",StoreRuleEngine.Evaluate(Item,policy with{Rules=[rule with{Value="2"}]}).Price);
 }
 [Theory][InlineData(0,"10")][InlineData(199,"10")][InlineData(200,"10")][InlineData(201,"13")][InlineData(213,"13")][InlineData(214,"16")][InlineData(226,"16")]
 public void ItemLevelStepsUseConfiguredReferenceAndRoundUpAtBoundaries(int level,string expected)
 {
  var policy=new StorePolicy(DefaultPrice:"10",Rules:[Rule with{PriceMode="ilvl-step",Value="3",ReferenceItemLevel=200,ItemLevelStep=13}]);
  Assert.Equal(expected,StoreRuleEngine.Evaluate(Item with{ItemLevel=level},policy).Price);
 }
 [Fact]public void ActiveCatalogRequiresPositiveFallbackAndOversizedCalculationUsesBase()
 {
  Assert.Throws<DemoException>(()=>StorePricing.Validate(new StorePolicy(Enabled:true)));
  foreach(var rule in new[]{Rule with{ItemLevelStep=0},Rule with{ReferenceItemLevel=-1}})Assert.Throws<DemoException>(()=>StorePricing.Validate(new StorePolicy(Rules:[rule])));
  Assert.Equal("10",StoreRuleEngine.Evaluate(Item,new(DefaultPrice:"10",Rules:[Rule with{PriceMode="ilvl",Value=new string('9',60)}])).Price);
 }
 [Fact]public void HostileRulesAndUnboundedCriteriaFailWithValidationErrors()
 {
  foreach(var r in new[]{Rule with{Id=""},Rule with{Categories=[]},Rule with{Qualities=[8]},Rule with{Sources=["made-up"]},Rule with{PriceMode="free"},Rule with{Value="-1"},Rule with{ItemIds=[0]},Rule with{MapIds=[-1]},Rule with{Taxa=["armor:99"]},Rule with{MaxItemLevel=100,MinItemLevel=200},Rule with{Slots=[null!]}})Assert.Throws<DemoException>(()=>StorePricing.Validate(new StorePolicy(Rules:[r])));
  Assert.Throws<DemoException>(()=>StorePricing.Validate(new StorePolicy(Rules:[Rule,Rule])));Assert.Throws<DemoException>(()=>StorePricing.Validate(new StorePolicy(Rules:[null!])));
  Assert.Throws<DemoException>(()=>StorePricing.Validate(new StoreQuery(null!)));Assert.Throws<DemoException>(()=>StorePricing.Validate(new StoreQuery("1",Source:"sql")));
 }
 [Fact]public void ProvenOriginsKeepAllReachableAlternativesButDoNotInheritReagentSources()
 {
  var raid=new StoreOrigin("raid",533);var world=new StoreOrigin("world",571);var craft=new StoreOrigin("crafting");
  var result=StoreSources.Resolve([new("boss",[],"Raid",Origin:raid),new("ore",[],"World",Origin:world),new("item",["boss","ore"],""),new("item",[],"Crafting",Origin:craft),new("item",["blocked"],"Blocked",Origin:new("dungeon",632)),new("blocked",[],"ICC",true)]);
  Assert.Equal(new[]{craft,raid}.OrderBy(x=>x.Kind),result["item"].Origins!.OrderBy(x=>x.Kind));Assert.DoesNotContain(world,result["item"].Origins!);
 }
 [Fact]public void SetPriceAndStacksAggregateQuantitiesExactlyAndEnforceUniqueLimits()
 {
  var set=new StoreSetDefinition(Guid.NewGuid().ToString("N"),"Set",Lines:[new(1,2),new(1,3)]);var t=Item with{Stack=3};
  Assert.Equal(new[]{new StoreStack(1,3),new StoreStack(1,2)},StoreSetRules.Stacks(set.Lines!,new Dictionary<int,StoreTemplate>{{1,t}}));
  Assert.Equal("45035996273704965",StoreSetRules.Price(set,new Dictionary<int,string?>{{1,"9007199254740993"}}));Assert.Null(StoreSetRules.Price(set,new Dictionary<int,string?>()));Assert.Equal("9",StoreSetRules.Price(set with{PriceOverride="9"},new Dictionary<int,string?>()));
  Assert.Throws<DemoException>(()=>StoreSetRules.Stacks(set.Lines!,new Dictionary<int,StoreTemplate>{{1,t with{MaxCount=1}}}));Assert.Throws<DemoException>(()=>StoreSetRules.Stacks(set.Lines!,new Dictionary<int,StoreTemplate>{{1,t with{Category="mount"}}}));
  Assert.Throws<DemoException>(()=>StoreSetRules.Stacks([new(1,37)],new Dictionary<int,StoreTemplate>{{1,Item}}));
 }
 [Fact]public void InvalidOrOversizedSetsNeverBecomeDeliverable()
 {
  var set=new StoreSetDefinition(Guid.NewGuid().ToString("N"),"Set",Lines:[new(1)]);Assert.Equal("Set",StoreSetRules.Validate(set).Name);
  foreach(var s in new[]{set with{Id="bad"},set with{Lines=[]},set with{Lines=[new(1,0)]},set with{Lines=[new(1,201)]},set with{PriceOverride="0"},set with{ClassKey="fake"},set with{Lines=[null!]}})Assert.Throws<DemoException>(()=>StoreSetRules.Validate(s));
 }
 [Fact]public void SetMailProofRequiresEveryExactAttachmentAndRejectsDuplicateOrChangedParcels()
 {
  var stacks=Enumerable.Range(1,25).Select(n=>new StoreStack(n,1)).ToArray();Assert.Equal(new[]{12,12,1},StoreSetDelivery.Parts(stacks).Select(x=>x.Length));
  var rows=new[]{new StoreMailProof(9,42,42,"Subject","Body",0,0,0,61,100,1,2),new StoreMailProof(9,42,42,"Subject","Body",0,0,0,61,101,2,1)};var expected=new[]{new StoreStack(1,2),new StoreStack(2,1)};
  Assert.Equal("mail:9",StoreSetDelivery.Confirm(rows,expected,42,"Subject","Body"));Assert.Null(StoreSetDelivery.Confirm(rows.Take(1).ToArray(),expected,42,"Subject","Body"));
  foreach(var changed in new[]{rows[1] with{ItemGuid=100},rows[1] with{MailId=10},rows[1] with{Money=1},rows[1] with{Cod=1},rows[1] with{Sender=0},rows[1] with{Receiver=43},rows[1] with{ItemId=3},rows[1] with{Count=2},rows[1] with{Body="Other"},rows[1] with{Subject="Other"},rows[1] with{MessageType=1},rows[1] with{Stationery=41}})Assert.Null(StoreSetDelivery.Confirm([rows[0],changed],expected,42,"Subject","Body"));
 }
 [Fact]public void FfImportReadsOnlyBaseItemsAndBindsPreviewToRequestedCharacterAndProfile()
 {
  using var doc=JsonDocument.Parse("""{"ok":true,"status":"preview","characterGuid":42,"level":80,"gear":"normal","spec":"paladin.protection","items":[{"item":100,"slot":0},{"item":101,"slot":1}],"enhancements":[{"item":999}],"talents":[123]}""");var f=new FastForwardOptions("apply","paladin",80,"normal","Protection");var set=StoreFfPlans.Parse(doc.RootElement,"42",f);
  Assert.False(set.Enabled);Assert.Equal("paladin",set.ClassKey);Assert.Equal(new[]{100,101},set.Lines!.Select(x=>x.ItemId));Assert.Null(set.PriceOverride);
  Assert.Throws<DemoException>(()=>StoreFfPlans.Parse(doc.RootElement,"43",f));Assert.Throws<DemoException>(()=>StoreFfPlans.Parse(doc.RootElement,"42",f with{Spec="Holy"}));Assert.Throws<DemoException>(()=>StoreFfPlans.Parse(doc.RootElement,"42",f with{Level=70}));
  using var malformed=JsonDocument.Parse("""{"ok":true,"items":[{}]}""");Assert.Equal(422,Assert.Throws<DemoException>(()=>StoreFfPlans.Parse(malformed.RootElement,null,null)).StatusCode);
 }
 [Theory][InlineData("death-knight","Blood tank","death-knight.blood")][InlineData("druid","Feral Cat","druid.cat")][InlineData("druid","Feral Bear","druid.bear")][InlineData("hunter","Beast Mastery","hunter.beast-mastery")]
 public void FfImportAcceptsNativeClassAndSpecializationKeys(string cls,string spec,string nativeSpec)
 {
  var root=JsonSerializer.SerializeToElement(new{ok=true,status="preview",characterGuid=42,level=80,gear="normal",spec=nativeSpec,items=new[]{new{item=100,slot=0}}});var result=StoreFfPlans.Parse(root,"42",new("apply",cls,80,"normal",spec));Assert.Equal(cls,result.ClassKey);Assert.Equal(nativeSpec,result.Spec);Assert.False(result.Enabled);
 }

}
