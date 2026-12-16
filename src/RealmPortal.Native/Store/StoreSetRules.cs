using System.Globalization;
using System.Numerics;
using RealmPortal.Contracts;
namespace RealmPortal.Native.Store;
public sealed record StoreStack(int ItemId,int Count);
public static class StoreSetRules
{
 public static StoreSetDefinition Validate(StoreSetDefinition set)
 {
  if(set is null||set.Spec is null||set.Origin is null||set.ClassKey is null||!Guid.TryParseExact(set.Id,"N",out _)||string.IsNullOrWhiteSpace(set.Name)||set.Name.Length>120||set.Revision<0||set.Spec.Length>100||set.Origin.Length>300||set.ClassKey!="all"&&!CatalogRules.Classes.ContainsKey(set.ClassKey)||set.Lines is not {Length:>0 and <=36}||set.Lines.Any(x=>x is null||x.Slot is null||x.ItemId<1||x.Quantity is <1 or >200||x.Slot.Length>40))throw new DemoException("Érvénytelen itemszett.");
  if(set.PriceOverride is not null)StorePricing.Amount(set.PriceOverride,false);return set with{Name=set.Name.Trim()};
 }
 public static StoreStack[] Stacks(StoreSetLine[] lines,IReadOnlyDictionary<int,StoreTemplate> items)
 {
  var stacks=new List<StoreStack>();foreach(var group in lines.GroupBy(x=>x.ItemId).OrderBy(x=>x.Key))
  {
   if(!items.TryGetValue(group.Key,out var item)||item.Stack<1)throw new DemoException("A szett itemadatai hiányosak.");var count=group.Sum(x=>x.Quantity);if((StoreTaxonomy.Canonical(item.Category) is "mount" or "companion")&&count>1||item.MaxCount>0&&count>item.MaxCount)throw new DemoException("A szett túllépi egy Unique item korlátját.");
   while(count>0){var n=Math.Min(count,item.Stack);stacks.Add(new(group.Key,n));count-=n;if(stacks.Count>36)throw new DemoException("Egy szett legfeljebb 36 itemstacket tartalmazhat.");}
  }
  return stacks.ToArray();
 }
 public static string? Price(StoreSetDefinition set,IReadOnlyDictionary<int,string?> prices)
 {
  if(set.PriceOverride is not null)return StorePricing.Amount(set.PriceOverride,false);var total=BigInteger.Zero;
  foreach(var line in set.Lines??[]){if(!prices.TryGetValue(line.ItemId,out var price)||price is null)return null;total+=BigInteger.Parse(StorePricing.Amount(price,false),CultureInfo.InvariantCulture)*line.Quantity;}
  return total>0?StorePricing.Amount(total.ToString(CultureInfo.InvariantCulture),false):null;
 }
}
