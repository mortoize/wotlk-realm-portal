using System.Globalization;
using MySqlConnector;
using RealmPortal.Contracts;
namespace RealmPortal.Native;

public sealed record JournalCharacter(uint Id,string Name,uint Account);
/// <summary>Bounded read-only current identity lookups. Historical IDs remain portal-owned.</summary>
public static class JournalIdentityReader
{
 public const int Limit=1000;
 public static string? Numeric(string value)=>uint.TryParse(value.Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out var id)?id.ToString(CultureInfo.InvariantCulture):null;
 private static string Pattern(string value)=>"%"+value.Trim().ToLowerInvariant().Replace("!","!!").Replace("%","!%").Replace("_","!_")+"%";
 public static void CheckCount(int count){if(count>Limit)throw new DemoException("Túl sok azonosító illeszkedik. Pontosítsd a naplószűrést.");}
 public static async Task<Dictionary<string,string>> FindAccounts(MySqlConnection connection,string database,string term,CancellationToken token)
 {
  var numeric=Numeric(term);var where=numeric is null?"LOWER(username) LIKE @term ESCAPE '!'":"id=@term";
  await using var q=new MySqlCommand($"SELECT id,username FROM {NativeOptions.Identifier(database)}.account WHERE {where} LIMIT {Limit+1}",connection);
  q.Parameters.AddWithValue("@term",numeric??Pattern(term));return await Accounts(q,token);
 }
 public static async Task<Dictionary<string,string>> AccountNames(MySqlConnection connection,string database,string[] ids,CancellationToken token)
 {
  if(ids.Length==0)return [];CheckCount(ids.Length);
  await using var q=new MySqlCommand($"SELECT id,username FROM {NativeOptions.Identifier(database)}.account WHERE id IN ("+Parameters(qty:ids.Length,"a")+")",connection);
  Bind(q,ids,"a");return await Accounts(q,token);
 }
 private static string Parameters(int qty,string prefix)=>string.Join(',',Enumerable.Range(0,qty).Select(i=>"@"+prefix+i));
 private static void Bind(MySqlCommand command,string[] ids,string prefix){for(var i=0;i<ids.Length;i++)command.Parameters.AddWithValue("@"+prefix+i,ids[i]);}
 private static async Task<Dictionary<string,string>> Accounts(MySqlCommand command,CancellationToken token)
 {
  var rows=new Dictionary<string,string>();await using var reader=await command.ExecuteReaderAsync(token);
  while(await reader.ReadAsync(token)){rows.Add(reader.GetUInt32(0).ToString(CultureInfo.InvariantCulture),reader.GetString(1));CheckCount(rows.Count);}return rows;
 }
 public static async Task<string[]> FindCharacters(MySqlConnection connection,string database,string? term,string[]? accounts,CancellationToken token)
 {
  if(accounts is {Length:0})return [];if(accounts is not null)CheckCount(accounts.Length);
  var numeric=term is null?null:Numeric(term);
  var where=term is null?"account IN ("+Parameters(accounts!.Length,"a")+")":numeric is null?"LOWER(name) LIKE @term ESCAPE '!'":"guid=@term";
  await using var q=new MySqlCommand($"SELECT guid FROM {NativeOptions.Identifier(database)}.characters WHERE {where} LIMIT {Limit+1}",connection);
  if(term is not null)q.Parameters.AddWithValue("@term",numeric??Pattern(term));else Bind(q,accounts!,"a");
  var ids=new List<string>();await using var reader=await q.ExecuteReaderAsync(token);
  while(await reader.ReadAsync(token)){ids.Add(reader.GetUInt32(0).ToString(CultureInfo.InvariantCulture));CheckCount(ids.Count);}return ids.ToArray();
 }
 public static async Task<JournalCharacter[]> CharacterNames(MySqlConnection connection,string database,string[] ids,CancellationToken token)
 {
  if(ids.Length==0)return [];CheckCount(ids.Length);
  await using var q=new MySqlCommand($"SELECT guid,name,account FROM {NativeOptions.Identifier(database)}.characters WHERE guid IN ("+Parameters(ids.Length,"g")+")",connection);Bind(q,ids,"g");
  var rows=new List<JournalCharacter>();await using var reader=await q.ExecuteReaderAsync(token);
  while(await reader.ReadAsync(token))rows.Add(new(reader.GetUInt32(0),reader.GetString(1),reader.GetUInt32(2)));return rows.ToArray();
 }
}
