using System.Text;
using RealmPortal.Native;
using RealmPortal.Contracts;
using Xunit;
namespace RealmPortal.Native.Tests;

public sealed class ArmoryDataTests
{
 [Fact]public void NativeTalentsUseSpecMasksHighestRanksActiveGroupAndGlyphTypes()
 {
  using var f=new Fixture();f.Metadata();var data=new NativeArmoryData(f.Root);
  var builds=data.Builds(8,2,1,new Dictionary<uint,int>{{110,1},{111,3},{120,2}},new Dictionary<int,uint[]>{{1,[77,78]}});
  Assert.Equal(2,builds.Length);Assert.False(builds[0].Active);Assert.True(builds[1].Active);Assert.Equal("0 / 2 / 0",builds[0].Distribution);Assert.Equal("1 / 2 / 0",builds[1].Distribution);Assert.Equal("Frost",builds[1].Name);
  var node=Assert.Single(builds[0].Trees!.SelectMany(t=>t.Nodes),n=>n.Id==10);Assert.Equal(2,node.Rank);Assert.Equal(2,node.MaxRank);Assert.Equal(111,node.SpellId);Assert.Equal("Improved Frostbolt",node.Name);Assert.Equal(0,node.Row);Assert.Equal(0,node.Column);
  var prerequisite=Assert.Single(builds[1].Trees!.SelectMany(t=>t.Nodes),n=>n.Id==11);Assert.Equal(10,prerequisite.RequiresTalentId);Assert.Equal(2,prerequisite.RequiresRank);
  Assert.Equal(new[]{"Major","Minor"},builds[1].Glyphs!.Select(g=>g.Type));Assert.Equal(new[]{"Glyph of Frostbolt","Glyph of Slow Fall"},builds[1].Glyphs!.Select(g=>g.Name));Assert.Equal("Frost",data.Specialization(8,1,new Dictionary<uint,int>{{111,3},{120,2}}));Assert.Empty(data.Builds(1,1,0,new Dictionary<uint,int>()));
 }
 [Fact]public void NativeAchievementCatalogFiltersStatisticsFactionAndHiddenUnearnedRecords()
 {
  using var f=new Fixture();f.Metadata();var data=new NativeArmoryData(f.Root);var completed=new Dictionary<uint,long>{{200,1234567}};
  var all=data.CharacterAchievements("Alliance",completed);Assert.Single(all);Assert.Equal("Level 10",all[0].Name);Assert.Equal("Reach level 10.",all[0].Description);Assert.Equal(10,all[0].Points);Assert.Equal("Character / General",all[0].Category);Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1234567),all[0].CompletedAt);
  Assert.Contains(data.CharacterAchievements("Horde",completed),a=>a.Id==201&&!a.CompletedAt.HasValue);completed[203]=1234568;Assert.Contains(data.CharacterAchievements("Alliance",completed),a=>a.Id==203&&a.CompletedAt.HasValue);Assert.DoesNotContain(data.CharacterAchievements("Alliance",completed),a=>a.Id==202);
 }
 [Fact]public void ProfessionMetadataCountsCraftSpellsWithoutIncludingPassiveSkills()
 {using var f=new Fixture();f.Metadata();var data=new NativeArmoryData(f.Root);Assert.Equal(new uint[]{140},data.Recipes[164].Order());Assert.Equal("Copper Bracers",data.Spells[140].Name);Assert.False(data.Spells[150].Recipe);}
 [Fact]public void ArmoryMetadataRejectsForeignFieldsAndOutOfBoundsStrings()
 {using var f=new Fixture();f.Write("Spell",233,[]);Assert.Throws<InvalidDataException>(()=>new NativeArmoryData(f.Root));f.Write("Spell",234,[new Dictionary<int,uint>{{136,999}}]);Assert.Throws<InvalidDataException>(()=>new NativeArmoryData(f.Root));}
 [Fact]public void RewardTimezoneChoicesArePortableUniqueAndIncludeTheExistingDefaults()
 {Assert.Equal("UTC",RewardTimeZones.Ids[0]);Assert.Equal("Europe/Budapest",RewardTimeZones.Ids[1]);Assert.Equal(RewardTimeZones.Ids.Count,RewardTimeZones.Ids.Distinct().Count());Assert.All(RewardTimeZones.Ids,id=>Assert.True(TimeZoneInfo.TryFindSystemTimeZoneById(id,out _),id));}
 private sealed class Fixture:IDisposable
 {
  public string Root{get;}=Path.Combine(Path.GetTempPath(),"realmportal-armory-"+Guid.NewGuid().ToString("N"));private readonly List<byte> strings=[0];
  public Fixture()=>Directory.CreateDirectory(Root);
  private uint S(string value){var at=(uint)strings.Count;strings.AddRange(Encoding.UTF8.GetBytes(value));strings.Add(0);return at;}
  public void Write(string name,int fields,Dictionary<int,uint>[] rows){using var writer=new BinaryWriter(File.Create(Path.Combine(Root,name+".dbc")));writer.Write(0x43424457u);writer.Write((uint)rows.Length);writer.Write((uint)fields);writer.Write((uint)fields*4);writer.Write((uint)strings.Count);foreach(var row in rows)for(var i=0;i<fields;i++)writer.Write(row.GetValueOrDefault(i));writer.Write(strings.ToArray());}
  public void Metadata()
  {
   Write("SpellIcon",2,[new(){{0,1},{1,S("Interface\\Icons\\Spell_Frost_FrostBolt02")}}]);
   Write("Spell",234,new[]{(110u,"Improved Frostbolt",0u),(111u,"Improved Frostbolt",0u),(120u,"Arcane Focus",0u),(130u,"Glyph of Frostbolt",0u),(131u,"Glyph of Slow Fall",0u),(140u,"Copper Bracers",24u),(150u,"Blacksmithing",36u)}.Select(x=>new Dictionary<int,uint>{{0,x.Item1},{136,S(x.Item2)},{133,1},{71,x.Item3}}).ToArray());
   Write("TalentTab",24,new[]{(40u,"Arcane",0u),(41u,"Frost",1u),(42u,"Fire",2u)}.Select(x=>new Dictionary<int,uint>{{0,x.Item1},{1,S(x.Item2)},{20,128},{22,x.Item3}}).ToArray());
   Write("Talent",23,[new(){{0,10},{1,41},{2,0},{3,0},{4,110},{5,111}},new(){{0,11},{1,40},{2,1},{3,1},{4,120},{13,10},{16,1}}]);
   Write("GlyphProperties",4,[new(){{0,77},{1,130},{2,0}},new(){{0,78},{1,131},{2,1}}]);
   Write("SkillLineAbility",14,[new(){{0,1},{1,164},{2,140}},new(){{0,2},{1,164},{2,150}},new(){{0,3},{1,164},{2,140}}]);
   Write("Achievement_Category",20,[new(){{0,100},{1,uint.MaxValue},{2,S("Character")}},new(){{0,1},{1,100},{2,S("General")}}]);
   Write("Achievement",62,new[]{(200u,"Level 10",uint.MaxValue,0u),(201u,"Horde achievement",0u,0u),(202u,"Statistics counter",uint.MaxValue,1u),(203u,"Hidden achievement",uint.MaxValue,2u)}.Select(x=>new Dictionary<int,uint>{{0,x.Item1},{1,x.Item3},{4,S(x.Item2)},{21,S("Reach level 10.")},{38,1},{39,10},{41,x.Item4},{42,1}}).ToArray());
  }
  public void Dispose(){var parent=Directory.GetParent(Path.GetFullPath(Root))!.FullName;Assert.Equal(Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar),parent,ignoreCase:OperatingSystem.IsWindows());Directory.Delete(Root,true);}
 }
}
