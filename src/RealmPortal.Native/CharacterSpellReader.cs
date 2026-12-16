using MySqlConnector;
namespace RealmPortal.Native;

/// <summary>All persisted known spells, independent of the currently selected spec.</summary>
public static class CharacterSpellReader
{
 public static async Task<HashSet<uint>> ReadAsync(MySqlConnection connection,string database,uint guid,CancellationToken token)
 {
  if(guid==0)throw new ArgumentOutOfRangeException(nameof(guid));
  await using var query=new MySqlCommand($"SELECT spell FROM {NativeOptions.Identifier(database)}.character_spell WHERE guid=@guid AND (specMask & 3)<>0",connection);
  query.Parameters.AddWithValue("@guid",guid);var result=new HashSet<uint>();
  await using var reader=await query.ExecuteReaderAsync(token);
  while(await reader.ReadAsync(token))result.Add(reader.GetUInt32(0));
  return result;
 }
}
