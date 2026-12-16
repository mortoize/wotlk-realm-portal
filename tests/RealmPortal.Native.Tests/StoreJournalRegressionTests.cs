using MySqlConnector;
using RealmPortal.Contracts;
using RealmPortal.Native;
using RealmPortal.Native.Persistence;
using Xunit;
namespace RealmPortal.Native.Tests;

[Collection("PortalMySql")]
public sealed class StoreJournalRegressionTests
{
 private static CancellationToken Token=>TestContext.Current.CancellationToken;
 private static async Task<MySqlConnection> Open(){var c=new MySqlConnection(SecurityPersistenceTests.Options().ConnectionString);await c.OpenAsync(Token);return c;}
 private static async Task Run(MySqlConnection c,string sql){await using var q=new MySqlCommand(sql,c);await q.ExecuteNonQueryAsync(Token);}
 [Fact]public async Task StoreKnownSpellsReadCurrentNativeSchemaAcrossAllSpecMasksWithoutDisabledColumn()
 {
  await using var c=await Open();await Run(c,"CREATE TEMPORARY TABLE character_spell(guid INT UNSIGNED NOT NULL,spell INT UNSIGNED NOT NULL,specMask TINYINT UNSIGNED NOT NULL,PRIMARY KEY(guid,spell)); INSERT INTO character_spell VALUES (198,100,0),(198,101,1),(198,102,2),(198,103,3),(198,104,4),(198,105,255),(4,999,3);");
  var known=await CharacterSpellReader.ReadAsync(c,c.Database,198,Token);Assert.Equal(new uint[]{101,102,103,105},known.Order().ToArray());
  Assert.Empty(await CharacterSpellReader.ReadAsync(c,c.Database,999,Token));
  await Assert.ThrowsAsync<ArgumentOutOfRangeException>(()=>CharacterSpellReader.ReadAsync(c,c.Database,0,Token));
  await Assert.ThrowsAsync<InvalidOperationException>(()=>CharacterSpellReader.ReadAsync(c,"db; DROP TABLE character_spell",198,Token));
 }
 [Fact]public async Task JournalIdentityLookupsMatchNamesCaseInsensitivelyAndTreatWildcardsLiterally()
 {
  await using var c=await Open();await Run(c,"CREATE TEMPORARY TABLE account(id INT UNSIGNED PRIMARY KEY,username VARCHAR(32) CHARACTER SET utf8mb4 COLLATE utf8mb4_general_ci); CREATE TEMPORARY TABLE characters(guid INT UNSIGNED PRIMARY KEY,name VARCHAR(32) CHARACTER SET utf8mb4 COLLATE utf8mb4_general_ci,account INT UNSIGNED); INSERT INTO account VALUES (1,'MiXeD'),(2,'Literal%Account'); INSERT INTO characters VALUES (7,'Flodarit',1),(8,'Other',2),(9,'Literal_Name',2);");
  Assert.Equal(new Dictionary<string,string>{{"1","MiXeD"}},await JournalIdentityReader.FindAccounts(c,c.Database,"mIxEd",Token));
  Assert.Equal("MiXeD",(await JournalIdentityReader.FindAccounts(c,c.Database,"0001",Token))["1"]);
  Assert.Equal(new[]{"2"},(await JournalIdentityReader.FindAccounts(c,c.Database,"%",Token)).Keys.ToArray());
  Assert.Equal(new[]{"7"},await JournalIdentityReader.FindCharacters(c,c.Database,"fLoDa",null,Token));
  Assert.Equal(new[]{"9"},await JournalIdentityReader.FindCharacters(c,c.Database,"_",null,Token));
  Assert.Equal(new[]{"7"},await JournalIdentityReader.FindCharacters(c,c.Database,null,["1"],Token));
  Assert.Empty(await JournalIdentityReader.FindCharacters(c,c.Database,null,[],Token));
  Assert.Equal(new JournalCharacter(7,"Flodarit",1),Assert.Single(await JournalIdentityReader.CharacterNames(c,c.Database,["7","999"],Token)));
  Assert.Empty(await JournalIdentityReader.AccountNames(c,c.Database,["999"],Token));
  await Run(c,"INSERT INTO account(id,username) VALUES "+string.Join(',',Enumerable.Range(1000,1001).Select(i=>$"({i},'Bound{i}')")));
  await Assert.ThrowsAsync<DemoException>(()=>JournalIdentityReader.FindAccounts(c,c.Database,"bound",Token));
  await Run(c,"DELETE FROM account WHERE id=2000");Assert.Equal(1000,(await JournalIdentityReader.FindAccounts(c,c.Database,"bound",Token)).Count);
  JournalIdentityReader.CheckCount(1000);Assert.Throws<DemoException>(()=>JournalIdentityReader.CheckCount(1001));Assert.Throws<DemoException>(()=>JournalIdentityReader.CheckCount(1002));
 }
 [Fact]public async Task JournalIdentityFiltersApplyBeforePagingAndKeepRealmGuidAndActorOwnerScopesSeparate()
 {
  var data=SecurityPersistenceTests.Options();var store=new MySqlPortalDocumentStore(new(){SecretsKey=new string('a',64)},data);await store.InitializeAsync(Token);var realm="sj-"+Guid.NewGuid().ToString("N")[..12];var at=DateTimeOffset.UtcNow;
  await store.UpdateAsync(doc=>
  {
   for(var i=0;i<31;i++)doc.Receipts["42:"+realm+i]=new("42",realm+i,"hash",realm,"7","Race Change","","accepted","Saved",at.AddTicks(i));
   doc.Receipts["420:"+realm]=new("420",realm,"hash",realm,"7","Race Change","","accepted","Wrong executor",at);
   doc.Receipts["42:"+realm+"other-target"]=new("42",realm+"other-target","hash",realm,"70","Race Change","","accepted","Wrong target",at);
   doc.Receipts["42:"+realm+"foreign"]=new("42",realm+"foreign","hash",realm+"x","7","Race Change","","accepted","Wrong realm",at);
   doc.Audit.Add(new(realm,new("GM","Race Change","","Saved",at)));
  },Token);
  var query=new OperationLogQuery(Realm:realm,Actor:"42",Character:"7",TargetAccount:"1",PageSize:10);
  var selection=new OperationLogSelection(["42"],["GM"],[realm+":7"],[realm+":7"]);
  var first=await store.QueryLogAsync(query,[realm],false,Token,selection);var second=await store.QueryLogAsync(query with{Page=2},[realm],false,Token,selection);
  Assert.Equal(31,first.Total);Assert.Equal(4,first.Pages);Assert.Equal(10,second.Rows.Length);Assert.Empty(first.Rows.Select(x=>x.Id).Intersect(second.Rows.Select(x=>x.Id)));
  Assert.All(second.Rows,x=>{Assert.Equal("42",x.ActorId);Assert.Equal("7",x.CharacterId);Assert.Equal(realm,x.RealmId);});
  Assert.Equal(0,(await store.QueryLogAsync(query,[realm],false,Token,selection with{CharacterKeys=[realm+"x:7"]})).Total);
  Assert.Equal(0,(await store.QueryLogAsync(query,[realm],false,Token,selection with{ActorIds=[]})).Total);
  var audit=await store.QueryLogAsync(new(Kind:"audit",Realm:realm,Actor:"42"),[realm],false,Token,new(["42"],["GM"]));Assert.Equal(1,audit.Total);Assert.Null(Assert.Single(audit.Rows).CharacterId);
  await Assert.ThrowsAsync<InvalidOperationException>(()=>store.QueryLogAsync(query,[realm],false,Token));
  Assert.Throws<DemoException>(()=>OperationLogRules.Validate(query with{Actor=new string('x',101)}));
  Assert.Throws<DemoException>(()=>OperationLogRules.Validate(query with{Kind="audit"}));
 }
}
