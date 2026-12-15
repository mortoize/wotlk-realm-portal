using System.Buffers.Binary;
using System.Text;
using RealmPortal.Contracts;
namespace RealmPortal.Native;

public sealed record NativeSpell(uint Id,string Name,string Icon,bool Recipe);
public sealed record NativeTalent(uint Id,uint Tab,int Row,int Column,uint[] Ranks,uint Requires,int RequiresRank);
public sealed record NativeTalentTab(uint Id,string Name,uint ClassMask,int Order);
public sealed record NativeAchievement(uint Id,string Name,string Description,int Category,string CategoryName,int Points,int Faction,uint Flags,string Icon);

/// <summary>Read-only metadata from the operator's own 3.3.5a client data; nothing is distributed with the portal.</summary>
public sealed class NativeArmoryData
{
 public Dictionary<uint,NativeSpell> Spells {get;}=[];
 public Dictionary<uint,NativeTalent> Talents {get;}=[];
 public Dictionary<uint,NativeTalentTab> Tabs {get;}=[];
 public Dictionary<uint,NativeAchievement> Achievements {get;}=[];
 public Dictionary<int,HashSet<uint>> Recipes {get;}=[];
 public Dictionary<uint,(uint Spell,bool Minor)> Glyphs {get;}=[];
 public Dictionary<uint,(NativeTalent Talent,int Rank)> TalentRanks {get;}=[];
 public NativeArmoryData(string root)
 {
  var icons=new Dictionary<uint,string>();
  foreach(var r in Wdbc.Read(root,"SpellIcon",2))icons[r.U(0)]=r.S(1);
  foreach(var r in Wdbc.Read(root,"Spell",234))Spells[r.U(0)]=new(r.U(0),r.S(136),icons.GetValueOrDefault(r.U(133),""),Enumerable.Range(71,3).Any(i=>r.U(i) is 24 or 53 or 54 or 157));
  foreach(var r in Wdbc.Read(root,"TalentTab",24))if(r.U(20)!=0)Tabs[r.U(0)]=new(r.U(0),r.S(1),r.U(20),r.I(22));
  foreach(var r in Wdbc.Read(root,"Talent",23))if(Tabs.ContainsKey(r.U(1)))Talents[r.U(0)]=new(r.U(0),r.U(1),r.I(2),r.I(3),Enumerable.Range(4,5).Select(r.U).Where(v=>v!=0).ToArray(),r.U(13),r.U(13)==0?0:r.I(16)+1);
  foreach(var talent in Talents.Values)for(var rank=0;rank<talent.Ranks.Length;rank++)TalentRanks[talent.Ranks[rank]]=(talent,rank+1);
  var categories=Wdbc.Read(root,"Achievement_Category",20).ToDictionary(r=>r.I(0),r=>(Name:r.S(2),Parent:r.I(1)));
  string CategoryPath(int id){var names=new List<string>();var visited=new HashSet<int>();while(visited.Add(id)&&visited.Count<=16&&categories.TryGetValue(id,out var category)){names.Insert(0,category.Name);id=category.Parent;}return names.Count>0?string.Join(" / ",names):"Achievement";}
  foreach(var r in Wdbc.Read(root,"Achievement",62))Achievements[r.U(0)]=new(r.U(0),r.S(4),r.S(21),r.I(38),CategoryPath(r.I(38)),r.I(39),r.I(1),r.U(41),icons.GetValueOrDefault(r.U(42),""));
  foreach(var r in Wdbc.Read(root,"SkillLineAbility",14))if(Spells.TryGetValue(r.U(2),out var spell)&&spell.Recipe){if(!Recipes.TryGetValue(r.I(1),out var values))Recipes[r.I(1)]=values=[];values.Add(spell.Id);}
  foreach(var r in Wdbc.Read(root,"GlyphProperties",4))Glyphs[r.U(0)]=(r.U(1),r.U(2)!=0);
 }
 public TalentBuild[] Builds(int classId,int count,int active,IReadOnlyDictionary<uint,int> learned,IReadOnlyDictionary<int,uint[]>? glyphs=null)
 {
  var tabs=Tabs.Values.Where(t=>(t.ClassMask&(1u<<(classId-1)))!=0).OrderBy(t=>t.Order).ThenBy(t=>t.Id).ToArray();if(tabs.Length==0)return [];
  return Enumerable.Range(0,Math.Clamp(count,1,2)).Select(group=>
  {
   var trees=tabs.Select(tab=>
   {
    var nodes=Talents.Values.Where(t=>t.Tab==tab.Id).OrderBy(t=>t.Row).ThenBy(t=>t.Column).Select(t=>
    {var rank=t.Ranks.Select((spell,index)=>(spell,index)).Where(v=>learned.TryGetValue(v.spell,out var mask)&&(mask&(1<<group))!=0).Select(v=>v.index+1).DefaultIfEmpty(0).Max();var spellId=t.Ranks.ElementAtOrDefault(Math.Max(0,rank-1));var spell=Spells.GetValueOrDefault(spellId);return new TalentNode((int)t.Id,(int)spellId,spell?.Name??"Spell "+spellId,t.Row,t.Column,rank,t.Ranks.Length,spell?.Icon??"",(int)t.Requires,t.RequiresRank);}).ToArray();
    return new TalentTree((int)tab.Id,tab.Name,nodes.Sum(n=>n.Rank),nodes);
   }).ToArray();
   var top=trees.Max(t=>t.Points);var name=top==0?"—":string.Join(" / ",trees.Where(t=>t.Points==top).Select(t=>t.Name));
   var applied=(glyphs?.GetValueOrDefault(group)??[]).Where(id=>id!=0).Select(id=>{var definition=Glyphs.GetValueOrDefault(id);var spell=Spells.GetValueOrDefault(definition.Spell);return new GlyphInfo((int)id,spell?.Name??"Glyph "+id,definition.Minor?"Minor":"Major",spell?.Icon??"");}).ToArray();
   return new TalentBuild(name,string.Join(" / ",trees.Select(t=>t.Points)),group==active,group,trees,applied);
  }).ToArray();
 }
 public string Specialization(int classId,int active,IReadOnlyDictionary<uint,int> learned)
 {
  var ranks=learned.Where(v=>(v.Value&(1<<active))!=0&&TalentRanks.ContainsKey(v.Key)).Select(v=>TalentRanks[v.Key]).Where(v=>(Tabs[v.Talent.Tab].ClassMask&(1u<<(classId-1)))!=0).GroupBy(v=>v.Talent.Id).Select(g=>g.MaxBy(v=>v.Rank));
  var points=ranks.GroupBy(r=>r.Talent.Tab).ToDictionary(g=>g.Key,g=>g.Sum(r=>r.Rank));var top=points.Values.DefaultIfEmpty(0).Max();
  return top==0?"—":string.Join(" / ",Tabs.Values.Where(t=>(t.ClassMask&(1u<<(classId-1)))!=0&&points.GetValueOrDefault(t.Id)==top).OrderBy(t=>t.Order).Select(t=>t.Name));
 }
 public CharacterAchievement[] CharacterAchievements(string faction,IReadOnlyDictionary<uint,long> completed)=>Achievements.Values
  .Where(a=>!string.IsNullOrWhiteSpace(a.Name)&&(a.Flags&1)==0&&(a.Faction==-1||a.Faction==(faction=="Alliance"?1:0))&&((a.Flags&2)==0||completed.ContainsKey(a.Id)))
  .Select(a=>new CharacterAchievement((int)a.Id,a.Name,a.Description,a.Points,a.Category,a.CategoryName,completed.TryGetValue(a.Id,out var at)?DateTimeOffset.FromUnixTimeSeconds(at):null,a.Icon))
  .OrderByDescending(a=>a.CompletedAt).ThenBy(a=>a.Category,StringComparer.Ordinal).ThenBy(a=>a.Name,StringComparer.Ordinal).ToArray();
 internal sealed class Wdbc
 {
  private readonly byte[] bytes;private readonly int recordSize,stringsStart,stringsLength;
  private Wdbc(byte[] bytes,int recordSize,int stringsStart,int stringsLength){this.bytes=bytes;this.recordSize=recordSize;this.stringsStart=stringsStart;this.stringsLength=stringsLength;}
  internal readonly record struct Row(Wdbc File,int Offset)
  {
   public uint U(int field)=>BinaryPrimitives.ReadUInt32LittleEndian(File.bytes.AsSpan(Offset+field*4,4));
   public int I(int field)=>unchecked((int)U(field));
   public string S(int field){var offset=U(field);if(offset>=File.stringsLength)throw new InvalidDataException("Invalid WDBC string offset.");var start=File.stringsStart+(int)offset;var end=Array.IndexOf(File.bytes,(byte)0,start,File.stringsLength-(int)offset);if(end<0||end-start>65536)throw new InvalidDataException("Invalid WDBC string.");return Encoding.UTF8.GetString(File.bytes,start,end-start);}
  }
  public static Row[] Read(string root,string name,int fields)
  {
   if(string.IsNullOrEmpty(root))return [];
   var file=new[]{Path.Combine(root,name+".dbc"),Path.Combine(root,"enUS",name+".dbc"),Path.Combine(root,"enus",name+".dbc")}.FirstOrDefault(File.Exists);if(file is null)return [];
   var info=new FileInfo(file);if(info.Length is <20 or >160_000_000)throw new InvalidDataException("Invalid WDBC size.");
   var bytes=File.ReadAllBytes(file);uint H(int i)=>BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(i*4,4));
   var count=H(1);var width=H(2);var size=H(3);var strings=H(4);
   if(H(0)!=0x43424457||count>200000||width!=fields||size!=width*4||strings is <1 or >32_000_000||20L+(long)count*size+strings!=bytes.Length)throw new InvalidDataException("Invalid "+name+".dbc structure.");
   var parsed=new Wdbc(bytes,(int)size,checked(20+(int)(count*size)),(int)strings);
   return Enumerable.Range(0,(int)count).Select(i=>new Row(parsed,20+i*parsed.recordSize)).ToArray();
  }
 }
}
