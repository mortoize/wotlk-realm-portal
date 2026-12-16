using System.Globalization;
using System.Numerics;
using RealmPortal.Contracts;
namespace RealmPortal.Native.Store;

/// <summary>Exact unit SHARD price; multiply all factors before a single midpoint-up rounding.</summary>
public static class StoreRelativePricing
{
 public const string Mode="relative-ilvl";
 public static void Validate(StoreRule rule)
 {
  if(rule.ReferenceItemLevel is <1 or >999||rule.HeroicBonusPercent is <0 or >1000)
   throw new DemoException("A referencia iLvl 1–999, a Heroic felár 0–1000% lehet.");
  StorePricing.Amount(rule.Value,false);
  // Validate the largest configured input rather than silently dropping an oversized price to base.
  Price(rule,Math.Max(rule.MaxItemLevel,rule.ReferenceItemLevel),true);
 }
 public static string Price(StoreRule rule,int itemLevel,bool heroic)
 {
  var basis=BigInteger.Parse(StorePricing.Amount(rule.Value,false),CultureInfo.InvariantCulture);
  if(rule.ReferenceItemLevel is <1 or >999||rule.HeroicBonusPercent is <0 or >1000||itemLevel is <0 or >999)
   throw new DemoException("Érvénytelen referencia szerinti árazás.");
  var level=itemLevel==0?rule.ReferenceItemLevel:itemLevel;
  var numerator=basis*level*(100+(heroic?rule.HeroicBonusPercent:0));var denominator=new BigInteger(rule.ReferenceItemLevel)*100;
  var result=BigInteger.Max(BigInteger.One,(2*numerator+denominator)/(2*denominator)).ToString(CultureInfo.InvariantCulture);
  return StorePricing.Amount(result,false);
 }
}
