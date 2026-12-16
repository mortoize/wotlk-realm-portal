using MySqlConnector;
using RealmPortal.Native.Store;
using Xunit;
namespace RealmPortal.Native.Tests;

[Collection("PortalMySql")]
public sealed class StoreLootConditionsTests
{
 private static StoreLootCondition Team(int team=469,int branch=0)=>new(1,35216,1,0,branch,6,0,team,0,0,0);
 [Fact]public void TeamLootConditionsRespectAndOrBranchesAndRejectUnknownGates()
 {
  Assert.Empty(StoreLootConditions.Unproven([Team()]));Assert.Empty(StoreLootConditions.Unproven([Team(67)]));
  Assert.Empty(StoreLootConditions.Unproven([Team(),Team(67,1)]));Assert.Empty(StoreLootConditions.Unproven([Team(),Team()]));
  Assert.Contains((1,35216,1),StoreLootConditions.Unproven([Team(),Team(67)]));
  var unknown=Team()with{ConditionType=-12};Assert.Contains((1,35216,1),StoreLootConditions.Unproven([Team(),unknown]));
  Assert.Empty(StoreLootConditions.Unproven([Team(),unknown with{ElseGroup=1}]));
 }
 [Fact]public void OnlyExactNativePositivePlayerTeamConditionsAreProven()
 {
  foreach(var condition in new[]{Team()with{Type=23},Team()with{SourceId=1},Team()with{ConditionType=8},Team()with{Target=1},Team()with{Value1=123},Team()with{Value2=1},Team()with{Value3=1},Team()with{Negative=1}})
   Assert.Contains((condition.Type,condition.Group,condition.Entry),StoreLootConditions.Unproven([condition]));
  foreach(var type in new[]{1,4,10})Assert.Empty(StoreLootConditions.Unproven([Team()with{Type=type}]));
  Assert.Contains((1,35216,1),StoreLootConditions.Unproven([Team(),Team()with{SourceId=1,ElseGroup=1}]));
 }
 [Fact]public async Task NativeTeamLootSqlReaderUnlocksScriptedTrialReferenceChainWithoutAdmittingUnknownOrIccLoot()
 {
  var token=TestContext.Current.CancellationToken;await using var connection=new MySqlConnection(SecurityPersistenceTests.Options().ConnectionString);await connection.OpenAsync(token);
  await using(var query=new MySqlCommand("CREATE TEMPORARY TABLE conditions(SourceTypeOrReferenceId INT,SourceGroup INT UNSIGNED,SourceEntry INT,SourceId INT,ElseGroup INT,ConditionTypeOrReference INT,ConditionTarget TINYINT UNSIGNED,ConditionValue1 INT UNSIGNED,ConditionValue2 INT UNSIGNED,ConditionValue3 INT UNSIGNED,NegativeCondition TINYINT UNSIGNED); INSERT INTO conditions VALUES(1,35216,1,0,0,6,0,469,0,0,0),(1,35216,2,0,0,6,0,67,0,0,0),(10,34321,999,0,0,-12,0,0,0,0,0),(1,35216,3,0,0,6,0,469,0,0,0),(1,35216,3,0,0,8,0,999,0,0,0);",connection))await query.ExecuteNonQueryAsync(token);
  var unproven=await StoreLootConditions.ReadUnprovenAsync(connection,null,"realmportal_tests",token);
  Assert.Equal(new[]{(1,35216,3),(10,34321,999)},unproven.Order().ToArray());
  string[] Guards(int type,int group,int entry)=>unproven.Contains((type,group,entry))?["review-condition:"+type+":"+group+":"+entry]:[];
  var roots=StoreScriptSources.Trial(649,StoreScriptSources.TrialScript,[34780],[]);
  var proof=StoreSources.Resolve(roots.Concat(new StoreAcquisition[]{new("npc:35216",["npc:34780"],"Difficulty"),new("creature:35216",["npc:35216"],"Jaraxxus"),new("reference:34321",new[]{"creature:35216"}.Concat(Guards(1,35216,1)).ToArray(),""),new("item:47041",["reference:34321"],"Solace"),new("item:999",new[]{"reference:34321"}.Concat(Guards(10,34321,999)).ToArray(),"Unknown"),new("item:blocked",new[]{"creature:35216"}.Concat(Guards(1,35216,3)).ToArray(),"Complex"),new("icc",[],"Transport",StoreScriptSources.Excluded(672)),new("item:50340",["icc"],"ICC loot")}).ToArray());
  Assert.Equal("approved",proof["item:47041"].State);Assert.Equal(649,Assert.Single(proof["item:47041"].Origins!).MapId);
  Assert.Equal("review",proof["item:999"].State);Assert.Equal("review",proof["item:blocked"].State);Assert.Equal("excluded",proof["item:50340"].State);
  await Assert.ThrowsAsync<InvalidOperationException>(()=>StoreLootConditions.ReadUnprovenAsync(connection,null,"unsafe;db",token));
 }
}

