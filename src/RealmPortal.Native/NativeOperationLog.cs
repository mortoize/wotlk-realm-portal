using RealmPortal.Contracts;
namespace RealmPortal.Native;

public sealed partial class NativeBackend : IPortalOperations
{
 public async Task<OperationLogPage> GetOperationLogAsync(PortalActor actor,OperationLogQuery query,CancellationToken token=default)
 {
  actor=await GetSessionAsync(actor,token);var allowed=(await AdminRealms(actor,token)).Select(r=>r.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToArray();var global=await GlobalAdmin(actor,token);
  OperationLogRules.Validate(query);if(query.Realm!="all"&&(query.Realm=="global"?!global:!allowed.Contains(query.Realm)))throw new DemoException("Ehhez a realmhez nincs adminjog.",403);
  var page=await portalState.QueryLog(query,allowed,global,token);var ids=page.Rows.Select(r=>r.ActorId).Where(id=>uint.TryParse(id,out _)).Distinct().ToArray();
  if(ids.Length==0)return page;
  await using var connection=await Open(token);await using var names=new MySqlConnector.MySqlCommand($"SELECT id,username FROM {auth}.account WHERE id IN ("+string.Join(',',ids.Select((_,i)=>"@a"+i))+")",connection);
  for(var i=0;i<ids.Length;i++)names.Parameters.AddWithValue("@a"+i,ids[i]);var actors=new Dictionary<string,string>();await using(var reader=await names.ExecuteReaderAsync(token)){while(await reader.ReadAsync(token))actors[reader.GetUInt32(0).ToString(System.Globalization.CultureInfo.InvariantCulture)]=reader.GetString(1);}
  return page with{Rows=page.Rows.Select(r=>r with{Actor=r.ActorId is {} id?actors.GetValueOrDefault(id,r.Actor):r.Actor}).ToArray()};
 }
}
