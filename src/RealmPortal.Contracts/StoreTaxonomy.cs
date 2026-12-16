namespace RealmPortal.Contracts;
public sealed record StoreTaxon(string Key,string Name,string Category,int Subclass=-1);
public static class StoreTaxonomy
{
 public static StoreRule DefaultRule=>new("default","Pre-ICC Epic+",Categories:["weapon","armor","mount","companion"],Qualities:[4,5,6,7],Sources:Sources);
 public static readonly string[] Categories=["weapon","armor","container","mount","companion"];
 public static string Canonical(string value)=>value=="pet"?"companion":value;
 public static readonly string[] Sources=["vendor","eot","eof","dungeon","raid","world","quest","crafting","fishing","manual","pvp","other"];
 public static string SourceName(string value)=>value switch{"vendor"=>"Vendor","eot"=>"Emblem of Triumph","eof"=>"Emblem of Frost","dungeon"=>"5-man","raid"=>"Raid","world"=>"World Drop","quest"=>"Quest","crafting"=>"Crafting","fishing"=>"Fishing","manual"=>"Manual","pvp"=>"PvP",_=>"Other"};
 public static string CategoryName(string value)=>Canonical(value) switch{"weapon"=>"Weapon","armor"=>"Armor","container"=>"Container","mount"=>"Mount","companion"=>"Companion",_=>"All"};
 public static readonly StoreTaxon[] Taxa=Build();
 private static StoreTaxon[] Build()
 {
  var rows=new List<StoreTaxon>();
  void Add(string category,params (int Id,string Name)[] values){rows.Add(new(category,CategoryName(category),category));foreach(var v in values)rows.Add(new(category+":"+v.Id,v.Name,category,v.Id));}
  Add("weapon",(0,"One-Handed Axes"),(1,"Two-Handed Axes"),(2,"Bows"),(3,"Guns"),(4,"One-Handed Maces"),(5,"Two-Handed Maces"),(6,"Polearms"),(7,"One-Handed Swords"),(8,"Two-Handed Swords"),(10,"Staves"),(13,"Fist Weapons"),(14,"Miscellaneous"),(15,"Daggers"),(16,"Thrown"),(18,"Crossbows"),(19,"Wands"),(20,"Fishing Poles"));
  Add("armor",(0,"Miscellaneous"),(1,"Cloth"),(2,"Leather"),(3,"Mail"),(4,"Plate"),(6,"Shields"),(7,"Librams"),(8,"Idols"),(9,"Totems"),(10,"Sigils"));
  Add("container",(0,"Bags"),(1,"Soul Bags"),(2,"Herb Bags"),(3,"Enchanting Bags"),(4,"Engineering Bags"),(5,"Gem Bags"),(6,"Mining Bags"),(7,"Leatherworking Bags"),(8,"Inscription Bags"));Add("mount");Add("companion");return rows.ToArray();
 }
 public static string Key(string category,int subclass)=>Canonical(category) is "mount" or "companion"?Canonical(category):Canonical(category)+":"+subclass;
 public static int Mask(string kind)=>Array.IndexOf(Sources,kind) is var i&&i>=0?1<<i:0;
}
