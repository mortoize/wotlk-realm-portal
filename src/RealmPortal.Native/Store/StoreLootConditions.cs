using MySqlConnector;
namespace RealmPortal.Native.Store;

public sealed record StoreLootCondition(int Type,int Group,int Entry,int SourceId,int ElseGroup,int ConditionType,int Target,int Value1,int Value2,int Value3,int Negative);

/// <summary>Proves an attainable team branch; it never creates an acquisition source.</summary>
public static class StoreLootConditions
{
 public static HashSet<(int Type,int Group,int Entry)> Unproven(IEnumerable<StoreLootCondition> conditions)=>conditions.GroupBy(x=>(x.Type,x.Group,x.Entry)).Where(group=>!Attainable(group)).Select(group=>group.Key).ToHashSet();
 private static bool Attainable(IEnumerable<StoreLootCondition> conditions)
 {
  var rows=conditions.ToArray();if(rows.Any(x=>x.Type is not(1 or 4 or 10)||x.SourceId!=0))return false;
  // ElseGroup branches are OR; rows inside one branch are AND. Opposing teams in
  // the same branch are impossible. Unknown/reference/negative conditions fail closed.
  return rows.GroupBy(x=>x.ElseGroup).Any(branch=>branch.All(x=>x.ConditionType==6&&x.Target==0&&x.Value1 is 469 or 67&&x.Value2==0&&x.Value3==0&&x.Negative==0)&&branch.Select(x=>x.Value1).Distinct().Count()==1);
 }
 public static async Task<HashSet<(int Type,int Group,int Entry)>> ReadUnprovenAsync(MySqlConnection connection,MySqlTransaction? transaction,string world,CancellationToken token)
 {
  var rows=new List<StoreLootCondition>();await using var query=new MySqlCommand($"SELECT SourceTypeOrReferenceId,SourceGroup,SourceEntry,SourceId,ElseGroup,ConditionTypeOrReference,ConditionTarget,ConditionValue1,ConditionValue2,ConditionValue3,NegativeCondition FROM {NativeOptions.Identifier(world)}.conditions WHERE SourceTypeOrReferenceId>0",connection,transaction){CommandTimeout=90};
  await using var reader=await query.ExecuteReaderAsync(token);while(await reader.ReadAsync(token))rows.Add(new(reader.GetInt32(0),reader.GetInt32(1),reader.GetInt32(2),reader.GetInt32(3),reader.GetInt32(4),reader.GetInt32(5),reader.GetInt32(6),reader.GetInt32(7),reader.GetInt32(8),reader.GetInt32(9),reader.GetInt32(10)));
  return Unproven(rows);
 }
}
