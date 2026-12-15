using System.Globalization;
using MySqlConnector;
using RealmPortal.Contracts;
namespace RealmPortal.Native;

public sealed partial class NativeBackend
{
 private async Task<CharacterStat[]> SavedStats(NativeRealm realm,string guid,CancellationToken token)
 {
  await using var connection=await Open(token);await using var query=new MySqlCommand($"SELECT * FROM {C(realm)}.character_stats WHERE guid=@guid",connection);query.Parameters.AddWithValue("@guid",guid);
  await using var row=await query.ExecuteReaderAsync(token);if(!await row.ReadAsync(token))return [];
  var values=new List<CharacterStat>();
  foreach(var (group,field,label) in new[]{
   ("Resources","maxhealth","Health"),("Resources","maxpower1","Mana"),("Resources","maxpower2","Rage"),("Resources","maxpower3","Focus"),("Resources","maxpower4","Energy"),("Resources","maxpower5","Happiness"),("Resources","maxpower6","Runes"),("Resources","maxpower7","Runic Power"),
   ("Attributes","strength","Strength"),("Attributes","agility","Agility"),("Attributes","stamina","Stamina"),("Attributes","intellect","Intellect"),("Attributes","spirit","Spirit"),
   ("Defense","armor","Armor"),("Defense","blockPct","Block Chance"),("Defense","dodgePct","Dodge Chance"),("Defense","parryPct","Parry Chance"),("Defense","resilience","Resilience"),
   ("Melee","attackPower","Attack Power"),("Melee","critPct","Critical Strike"),("Ranged","rangedAttackPower","Ranged Attack Power"),("Ranged","rangedCritPct","Ranged Critical Strike"),("Spell","spellPower","Spell Power"),("Spell","spellCritPct","Spell Critical Strike"),
   ("Resistance","resHoly","Holy Resistance"),("Resistance","resFire","Fire Resistance"),("Resistance","resNature","Nature Resistance"),("Resistance","resFrost","Frost Resistance"),("Resistance","resShadow","Shadow Resistance"),("Resistance","resArcane","Arcane Resistance")})
  {
   var value=Convert.ToDecimal(row[field],CultureInfo.InvariantCulture);if(group=="Resources"&&value==0)continue;if(field is "maxpower2" or "maxpower7")value/=10;
   values.Add(new(label,value.ToString("0.##",CultureInfo.InvariantCulture)+(field.EndsWith("Pct",StringComparison.Ordinal)?"%":""),group));
  }
  return values.ToArray();
 }
 private async Task<TalentBuild[]> SavedTalents(NativeRealm realm,StoredCharacter character,CancellationToken token)
 {
  await using var connection=await Open(token);var learned=new Dictionary<uint,int>();
  await using(var query=new MySqlCommand($"SELECT spell,specMask FROM {C(realm)}.character_talent WHERE guid=@guid",connection))
  {query.Parameters.AddWithValue("@guid",character.Private.Id);await using var row=await query.ExecuteReaderAsync(token);while(await row.ReadAsync(token))learned[row.GetUInt32(0)]=row.GetInt32(1);}
  var glyphs=new Dictionary<int,uint[]>();
  await using(var query=new MySqlCommand($"SELECT talentGroup,glyph1,glyph2,glyph3,glyph4,glyph5,glyph6 FROM {C(realm)}.character_glyphs WHERE guid=@guid",connection))
  {query.Parameters.AddWithValue("@guid",character.Private.Id);await using var row=await query.ExecuteReaderAsync(token);while(await row.ReadAsync(token))glyphs[row.GetInt32(0)]=Enumerable.Range(1,6).Select(i=>row.GetUInt32(i)).ToArray();}
  return dbc.Armory.Builds(character.Appearance.ClassId,character.SpecCount,character.ActiveSpec,learned,glyphs);
 }
 private async Task<CharacterAchievement[]> SavedAchievements(NativeRealm realm,string guid,string faction,CancellationToken token)
 {
  await using var connection=await Open(token);await using var query=new MySqlCommand($"SELECT achievement,date FROM {C(realm)}.character_achievement WHERE guid=@guid",connection);query.Parameters.AddWithValue("@guid",guid);
  var completed=new Dictionary<uint,long>();await using var row=await query.ExecuteReaderAsync(token);while(await row.ReadAsync(token))completed[row.GetUInt32(0)]=row.GetInt64(1);
  return dbc.Armory.CharacterAchievements(faction,completed);
 }
}
