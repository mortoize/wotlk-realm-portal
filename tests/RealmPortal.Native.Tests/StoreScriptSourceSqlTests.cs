using MySqlConnector;
using RealmPortal.Native.Store;
using Xunit;
namespace RealmPortal.Native.Tests;

[Collection("PortalMySql")]
public sealed class StoreScriptSourceSqlTests
{
 [Fact]public async Task ScriptSourceReaderUsesNativeSchemaAndRejectsChangedOrMissingInstanceContract()
 {
  var token=TestContext.Current.CancellationToken;await using var connection=new MySqlConnection(SecurityPersistenceTests.Options().ConnectionString);await connection.OpenAsync(token);
  async Task Sql(string sql){await using var q=new MySqlCommand(sql,connection);await q.ExecuteNonQueryAsync(token);}
  await Sql("CREATE TEMPORARY TABLE instance_template(map SMALLINT UNSIGNED PRIMARY KEY,script VARCHAR(128) NOT NULL); CREATE TEMPORARY TABLE gameobject_template(entry INT UNSIGNED PRIMARY KEY,type TINYINT UNSIGNED NOT NULL); INSERT INTO instance_template VALUES(649,'instance_trial_of_the_crusader'); INSERT INTO gameobject_template VALUES(195631,3),(195635,3),(195632,1),(999999,3);");
  var sources=await StoreScriptSources.ReadAsync(connection,null,"realmportal_tests",[34780,34564,999999],token);
  Assert.Equal(new[]{"go:195631","go:195635","npc:34564","npc:34780"},sources.Select(r=>r.Target).Order().ToArray());
  Assert.All(sources,r=>Assert.Equal(649,r.Origin!.MapId));
  var first=StoreSourceVersion.Fingerprint([("portal-context:ToC",await StoreScriptSources.ContextAsync(connection,null,"realmportal_tests",token))],[]);
  await Sql("UPDATE instance_template SET script='unknown_instance' WHERE map=649;");
  Assert.Empty(await StoreScriptSources.ReadAsync(connection,null,"realmportal_tests",[34780],token));
  Assert.NotEqual(first,StoreSourceVersion.Fingerprint([("portal-context:ToC",await StoreScriptSources.ContextAsync(connection,null,"realmportal_tests",token))],[]));
  await Sql("DELETE FROM instance_template;");Assert.Equal("",await StoreScriptSources.ContextAsync(connection,null,"realmportal_tests",token));Assert.Empty(await StoreScriptSources.ReadAsync(connection,null,"realmportal_tests",[34780],token));
  await Assert.ThrowsAsync<InvalidOperationException>(()=>StoreScriptSources.ReadAsync(connection,null,"unsafe;db",[34780],token));
 }
}
