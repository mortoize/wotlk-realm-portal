using System.Globalization;
using System.Numerics;
using RealmPortal.Contracts;
namespace RealmPortal.Native.Store;
public sealed record StoreDecision(bool Included,string? Price,string RuleId,string RuleName);
public static class StoreRuleEngine
{
 public static StoreRule Default=>StoreTaxonomy.DefaultRule;
 public static StoreRule[] Rules(StorePolicy policy)=>policy.Rules??[Default];
 public static int[] Qualities(StorePolicy policy)=>Rules(policy).Where(x=>x.Enabled&&x.Include).SelectMany(x=>x.Qualities??[4,5,6,7]).Distinct().Order().ToArray();
 public static void Validate(StorePolicy policy)
 {
  var rules=Rules(policy);if(rules.Any(x=>x is null)||rules.Length>100||rules.Select(x=>x.Id).Distinct().Count()!=rules.Length)throw new DemoException("Legfeljebb 100, egyedi azonosítójú Store-szabály adható meg.");
  foreach(var r in rules)
  {
   if(string.IsNullOrWhiteSpace(r.Id)||r.Id.Length>64||string.IsNullOrWhiteSpace(r.Name)||r.Name.Length>120||r.MinItemLevel<0||r.MaxItemLevel>999||r.MinItemLevel>r.MaxItemLevel||r.ReferenceItemLevel is <0 or >999||r.ItemLevelStep is <1 or >999||r.Categories is {Length:0}||r.Categories?.Any(x=>!StoreTaxonomy.Categories.Contains(StoreTaxonomy.Canonical(x)))==true||r.Qualities is {Length:0}||r.Qualities?.Any(x=>x is <0 or >7)==true||r.Sources is {Length:0}||r.Sources?.Any(x=>!StoreTaxonomy.Sources.Contains(x))==true||r.Taxa?.Any(x=>!StoreTaxonomy.Taxa.Any(t=>t.Key==x))==true||r.MapIds is {Length:>150}||r.MapIds?.Any(x=>x<0)==true||r.ItemIds is {Length:>200}||r.ItemIds?.Any(x=>x<1)==true||r.Slots is {Length:>30}||r.Slots?.Any(x=>string.IsNullOrWhiteSpace(x)||x.Length>32)==true||r.PriceMode is not ("inherit" or "fixed" or "ilvl" or "vendor" or "eot" or "eof" or "ilvl-step" or "relative-ilvl"))throw new DemoException("Érvénytelen Store-szabály.");
   StorePricing.Amount(r.Value);if(r.Include&&r.PriceMode==StoreRelativePricing.Mode)StoreRelativePricing.Validate(r);
  }
 }
 public static StoreDecision Evaluate(StoreTemplate t,StorePolicy policy,string? manual=null,string evidence="")
 {
  if(!StoreContentRules.Safe(t.Quality,t.Name,t.Flags,t.FlagsExtra))return new(false,null,"","");
  // Free-text legacy evidence is retained for audit only; source eligibility is automatic.
  var origins=t.Origins??[];
  foreach(var r in Rules(policy).Where(x=>x.Enabled))
  {
   if(!(r.Categories??["weapon","armor","mount","companion"]).Select(StoreTaxonomy.Canonical).Contains(StoreTaxonomy.Canonical(t.Category))||!(r.Qualities??[4,5,6,7]).Contains(t.Quality)||t.ItemLevel<r.MinItemLevel||t.ItemLevel>r.MaxItemLevel||r.Taxa is {Length:>0}&&!r.Taxa.Contains(StoreTaxonomy.Key(t.Category,t.Subclass))||r.ItemIds is {Length:>0}&&!r.ItemIds.Contains(t.ItemId)||r.Slots is {Length:>0}&&!r.Slots.Contains(t.Slot))continue;
   var eligible=origins.Where(x=>((r.Sources??StoreTaxonomy.Sources).Contains(x.Kind)||x.Triumph>0&&(r.Sources??StoreTaxonomy.Sources).Contains("eot")||x.Frost>0&&(r.Sources??StoreTaxonomy.Sources).Contains("eof"))&&(r.MapIds is not {Length:>0}||r.MapIds.Contains(x.MapId))).ToArray();
   if(eligible.Length==0)continue;
   if(!r.Include)return new(false,null,r.Id,r.Name);
   if(manual is not null)return new(true,StorePricing.Amount(manual,false),r.Id,r.Name);
   BigInteger value=BigInteger.Parse(r.Value,CultureInfo.InvariantCulture);string? amount=null;
   if(r.PriceMode=="inherit"){var scoped=t with{Costs=eligible.Where(x=>x.Triumph>0||x.Frost>0).Select(x=>new StoreVendorCost(x.Triumph,x.Frost,x.OtherCost)).ToArray()};amount=StorePricing.Price(scoped,policy);}
   else if(r.PriceMode=="fixed")amount=value>0?value.ToString(CultureInfo.InvariantCulture):null;
   else if(r.PriceMode==StoreRelativePricing.Mode)amount=StoreRelativePricing.Price(r,t.ItemLevel,t.IsHeroic);
   else if(r.PriceMode=="ilvl-step")amount=(BigInteger.Parse(policy.DefaultPrice,CultureInfo.InvariantCulture)+Ceil(Math.Max(0,t.ItemLevel-r.ReferenceItemLevel),r.ItemLevelStep)*value).ToString(CultureInfo.InvariantCulture);
   else if(r.PriceMode=="ilvl")amount=value>0?(value*Math.Max(1,t.ItemLevel)).ToString(CultureInfo.InvariantCulture):null;
   else if(value>0)
   {
    var prices=eligible.Where(x=>!x.OtherCost).Select(x=>r.PriceMode switch{"vendor" when x.Kind=="vendor"=>Ceil(BigInteger.Parse(x.Copper,CultureInfo.InvariantCulture),value*Math.Max(1,t.BuyCount)),"eot" when x.Triumph>0&&x.Frost==0=>value*x.Triumph,"eof" when x.Frost>0&&x.Triumph==0=>value*x.Frost,_=>BigInteger.Zero}).Where(x=>x>0).ToArray();if(prices.Length>0)amount=prices.Min().ToString(CultureInfo.InvariantCulture);
   }
   if(amount is null||amount=="0"||amount.Length>60)amount=policy.DefaultPrice=="0"?null:StorePricing.Amount(policy.DefaultPrice,false);
   if(amount is not null)StorePricing.Amount(amount,false);return new(true,amount,r.Id,r.Name);
  }
  return new(false,null,"","");
 }
 private static BigInteger Ceil(BigInteger n,BigInteger d)=>n<=0?0:(n+d-1)/d;
}
