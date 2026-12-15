using RealmPortal.Contracts;
using Xunit;
namespace RealmPortal.Native.Tests;

public sealed class CharacterPricingTests
{
 [Theory]
 [InlineData("unstuck",false,false,false,false,"apply",false)]
 [InlineData("unstuck",true,false,false,false,"apply",true)]
 [InlineData("rename",true,false,false,false,"apply",true)]
 [InlineData("customize",true,false,false,false,"apply",true)]
 [InlineData("race",true,false,false,false,"apply",true)]
 [InlineData("faction",true,false,false,false,"apply",true)]
 [InlineData("race",false,false,false,false,"apply",false)]
 [InlineData("faction",false,false,false,false,"apply",false)]
 [InlineData("kick",false,false,false,false,"apply",true)]
 [InlineData("kick",true,false,false,false,"apply",false)]
 [InlineData("revive",false,false,false,false,"apply",true)]
 [InlineData("revive",true,false,false,false,"apply",true)]
 [InlineData("revive",false,true,false,false,"apply",false)]
 [InlineData("revive",true,true,false,false,"apply",false)]
 [InlineData("revive",false,true,true,false,"apply",true)]
 [InlineData("level",false,false,false,false,"apply",false)]
 [InlineData("level",true,false,false,false,"apply",false)]
 [InlineData("ff",true,false,false,false,"apply",true)]
 [InlineData("ff",false,false,false,false,"apply",false)]
 [InlineData("ff",false,false,false,true,"apply",true)]
 [InlineData("ff",true,false,false,true,"prepare",false)]
 public void CharacterOperationStateRulesRejectOnlyUnmetPrerequisites(string action,bool online,bool dead,bool resurrection,bool bot,string mode,bool blocked)
 {
  var c=new CharacterInfo("1","2","1","Example","mage",70,"Frost",online,null,"Stormwind","", "0",[],IsBot:bot,IsDead:dead,ResurrectionPending:resurrection);
  Assert.Equal(blocked,CharacterActionRules.BlockReason(action,c,mode) is not null);
  if(blocked)Assert.Throws<DemoException>(()=>CharacterActionRules.Validate(action,c,mode));else CharacterActionRules.Validate(action,c,mode);
 }
 [Fact]public void FastForwardPrepareNeedsNoSelectedCharacterButApplyDoes()
 {Assert.Null(CharacterActionRules.BlockReason("ff",null,"prepare"));Assert.NotNull(CharacterActionRules.BlockReason("ff",null,"apply"));}
 [Fact]public void FastForwardPricesAreIndependentByLevelAndGear()
 {
  var prices=ServicePricing.Complete(new Dictionary<string,string>{{"ff","12"}});
  Assert.Equal(new[]{"6","10","9","11","13","12","14","16"},ServicePricing.Profiles.Select(p=>ServicePricing.FastForward(prices,p.Level,p.Gear)));
  prices["ff:70:heroic"]="90071992547409931234";Assert.Equal("90071992547409931234",ServicePricing.FastForward(prices,70,"heroic"));Assert.Equal("9",ServicePricing.FastForward(prices,70,"normal"));Assert.Equal("14",ServicePricing.FastForward(prices,80,"heroic"));
  Assert.Throws<DemoException>(()=>ServicePricing.FastForward(prices,60,"heroic"));
  Assert.All(ServicePricing.Complete(new Dictionary<string,string>{{"ff","0"}}).Values,v=>Assert.Equal("0",v));
 }
 [Fact]public void AdditionalServiceRatesAreKnownAndValidated()
 {var prices=ServicePricing.Complete(new Dictionary<string,string>());Assert.All(new[]{"race","faction","transfer","merge"},key=>Assert.Equal("0",prices[key]));ServicePricing.Validate(prices,ServicePricing.CompleteServices(new Dictionary<string,bool>()));Assert.Throws<DemoException>(()=>ServicePricing.Validate(new Dictionary<string,string>{{"raw-soap","1"}},new Dictionary<string,bool>()));}
 [Theory]
 [InlineData("EUR","12.34",1234,1234)]
 [InlineData("USD","1",100,100)]
 [InlineData("HUF","500",500,50000)]
 public void PaymentCurrenciesPreserveExactProviderUnitConventions(string currency,string amount,long canonical,long stripe)
 {Assert.Equal(canonical,PaymentRules.Minor(amount,currency));Assert.Equal(stripe,PaymentRules.StripeMinor(canonical,currency));Assert.Equal(currency=="HUF"?"500":currency=="EUR"?"12.34":"1.00",PaymentRules.Major(canonical,currency));}
 [Theory]
 [InlineData("0","EUR")][InlineData("-1","EUR")][InlineData("1.001","EUR")][InlineData("1,00","EUR")][InlineData("1e2","USD")][InlineData("1.5","HUF")][InlineData("1","ABC")][InlineData("1000000.00","EUR")]
 public void InvalidPaymentAmountsAreRejected(string amount,string currency)=>Assert.Throws<DemoException>(()=>PaymentRules.Minor(amount,currency));
 [Fact]public void PaymentCatalogCurrencyIsConfigurableAndEnabledPackagesNeedAPrice()
 {foreach(var currency in PaymentRules.Currencies)PaymentRules.Validate(new(currency,[new("test","Test","10",currency=="HUF"?"500":"5.00",true)]));Assert.Throws<DemoException>(()=>PaymentRules.Validate(new("EUR",[new("test","Test","10","0",true)])));Assert.Throws<DemoException>(()=>PaymentRules.Validate(new("EUR",[new("test","Test","10","1",true),new("test","Other","20","2",true)])));}
}
