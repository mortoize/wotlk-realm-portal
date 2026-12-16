using RealmPortal.Contracts;
using MySqlConnector;
namespace RealmPortal.Native.Store;

/// <summary>Source-context adapters for the published 3.3.5 scripts; never an item allowlist.</summary>
public static class StoreScriptSources
{
 public const int TrialMap=649;
 public const string TrialScript="instance_trial_of_the_crusader";
 // TrialOfTheCrusader/trial_of_the_crusader.h and instance script, core2a359c8.
 public static readonly int[] TrialBosses=[34796,34799,35144,34797,34780,34497,34496,34564];
 public static readonly int[] TrialCaches=[195631,195632,195633,195635,195665,195666,195667,195668,195669,195670,195671,195672];
 public static int ContextMap(int map)=>map is 672 or 673?631:map;
 public static bool Excluded(int map)=>ContextMap(map) is 631 or 724;
 public static async Task<string> ContextAsync(MySqlConnection connection,MySqlTransaction? transaction,string world,CancellationToken token)
 {
  await using var q=new MySqlCommand($"SELECT script FROM {NativeOptions.Identifier(world)}.instance_template WHERE map=@map",connection,transaction);q.Parameters.AddWithValue("@map",TrialMap);
  return await q.ExecuteScalarAsync(token) as string??"";
 }
 public static async Task<StoreAcquisition[]> ReadAsync(MySqlConnection connection,MySqlTransaction? transaction,string world,IEnumerable<int> creatures,CancellationToken token)
 {
  var script=await ContextAsync(connection,transaction,world,token);if(script!=TrialScript)return [];
  var objects=new List<(int,int)>();await using var q=new MySqlCommand($"SELECT entry,type FROM {NativeOptions.Identifier(world)}.gameobject_template WHERE entry IN ({string.Join(',',TrialCaches)})",connection,transaction);
  await using var reader=await q.ExecuteReaderAsync(token);while(await reader.ReadAsync(token))objects.Add((reader.GetInt32(0),reader.GetInt32(1)));
  return Trial(TrialMap,script,creatures,objects);
 }
 public static StoreAcquisition[] Trial(int map,string script,IEnumerable<int> creatures,IEnumerable<(int Entry,int Type)> objects)
 {
  if(map!=TrialMap||script!=TrialScript)return [];
  var origin=new StoreOrigin("raid",TrialMap,"Trial of the Crusader");
  return creatures.Distinct().Where(TrialBosses.Contains).Select(id=>new StoreAcquisition("npc:"+id,[],"Scripted encounter · Trial of the Crusader",Origin:origin))
   .Concat(objects.Where(x=>x.Type==3&&TrialCaches.Contains(x.Entry)).Distinct().Select(x=>new StoreAcquisition("go:"+x.Entry,[],"Scripted cache · Trial of the Crusader",Origin:origin))).ToArray();
 }
}
