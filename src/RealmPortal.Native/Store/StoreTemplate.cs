using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using RealmPortal.Contracts;

namespace RealmPortal.Native.Store;

public sealed record StoreVendorCost(int Triumph,int Frost,bool OtherItems);
public sealed record StoreTemplate(int ItemId,string Name,int Class,int Subclass,int Quality,int InventoryType,int ItemLevel,int RequiredLevel,long Classes,long Races,int RequiredSkill,int RequiredSkillRank,int RequiredSpell,int ReputationFaction,int ReputationRank,int MaxCount,int Stack,int Binding,int LearnSpellId,string Category,StoreVendorCost[] Costs,string NativeHash="",uint Flags=0,uint FlagsExtra=0,long BuyPrice=0,int BuyCount=1,StoreOrigin[]? Origins=null)
{
 [System.Text.Json.Serialization.JsonIgnore]public bool IsHeroic=>(Flags&0x8)!=0;
 [System.Text.Json.Serialization.JsonIgnore]public string Faction=>StoreFaction.Label(FlagsExtra,Races);
 public string Slot=>InventoryType switch{1=>"Head",2=>"Neck",3=>"Shoulder",4=>"Shirt",5 or 20=>"Chest",6=>"Waist",7=>"Legs",8=>"Feet",9=>"Wrist",10=>"Hands",11=>"Finger",12=>"Trinket",13=>"One-Hand",14=>"Shield",15 or 25 or 26=>"Ranged",16=>"Back",17=>"Two-Hand",18=>"Bag",19=>"Tabard",21=>"Main Hand",22=>"Off Hand",23=>"Held In Off-hand",28=>"Relic",_=>Category=="mount"?"Mount":"Pet"};
 public string BindingName=>Binding switch{1=>"BoP",2=>"BoE",3=>"BoU",4 or 5=>"Quest",_=>"Not bound"};
 [System.Text.Json.Serialization.JsonIgnore]
 public string Fingerprint=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(this))));
 public bool LevelClassUsable(int level,int classId)=>level>=RequiredLevel&&(Classes==-1||Classes>0&&(Classes&(1L<<(classId-1)))!=0);
}
public static class StorePricing
{
 public static string Amount(string value,bool allowZero=true)
 {
  if(value is null||value.Length is <1 or >60||value.Any(c=>c is <'0' or >'9')||value.Length>1&&value[0]=='0'||!allowZero&&value=="0")throw new DemoException("Érvényes egész SHARD-ár szükséges.");
  return value;
 }
 public static StorePolicy Validate(StorePolicy policy)
 {
  if(policy is null)throw new DemoException("Érvénytelen Store-szabály.");Amount(policy.DefaultPrice,!policy.Enabled);Amount(policy.TriumphPrice);Amount(policy.FrostPrice);StoreRuleEngine.Validate(policy);
  return policy;
 }
 public static string? Price(StoreTemplate item,StorePolicy policy,string? manual=null)
 {
  if(manual is not null)return Amount(manual,false);
  var possible=new List<BigInteger>();
  foreach(var cost in item.Costs.Where(x=>!x.OtherItems&&(x.Triumph>0||x.Frost>0)))
  {
   if(cost.Triumph>0&&policy.TriumphPrice=="0"||cost.Frost>0&&policy.FrostPrice=="0")continue;
   possible.Add(cost.Triumph*BigInteger.Parse(Amount(policy.TriumphPrice),CultureInfo.InvariantCulture)+cost.Frost*BigInteger.Parse(Amount(policy.FrostPrice),CultureInfo.InvariantCulture));
  }
  if(possible.Count==0)return policy.DefaultPrice=="0"?null:Amount(policy.DefaultPrice,false);
  var value=possible.Min().ToString(CultureInfo.InvariantCulture);return value.Length<=60?value:policy.DefaultPrice=="0"?null:Amount(policy.DefaultPrice,false);
 }
 public static StoreQuery Validate(StoreQuery q,bool admin=false)
 {
  if(q is null||q.RealmId is null||q.Search is null||q.Slot is null||q.RealmId.Length is <1 or >32||q.Search.Length>100||q.Category is not ("all" or "weapon" or "armor" or "pet" or "companion" or "container" or "mount")||q.Quality is <0 or >7||q.Slot.Length>32||q.MinItemLevel is <0 or >999||q.MaxItemLevel is <0 or >999||(q.MinItemLevel??0)>(q.MaxItemLevel??999)||q.Sort is not ("name" or "price" or "ilvl" or "level")||q.Page is <1 or >10000||q.PageSize is not (10 or 20 or 50)||q.State is not ("all" or "approved" or "excluded" or "review" or "unpriced" or "included" or "omitted")||!admin&&q.State!="all")throw new DemoException("Érvénytelen Store-szűrés.");
  if(q.Taxon!="all"&&!StoreTaxonomy.Taxa.Any(x=>x.Key==q.Taxon)||q.Source!="all"&&!StoreTaxonomy.Sources.Contains(q.Source))throw new DemoException("Érvénytelen Store-szűrés.");
  return q with{Search=q.Search.Trim(),Category=StoreTaxonomy.Canonical(q.Category)};
 }
}
