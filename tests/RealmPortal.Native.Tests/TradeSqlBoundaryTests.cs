using MySqlConnector;
using Xunit;
namespace RealmPortal.Native.Tests;

/// <summary>Isolated SQL experiments, not tests of a running AzerothCore world/session.</summary>
[Collection("PortalMySql")]
public sealed class TradeSqlBoundaryTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private static async Task<MySqlConnection> Open()
    {
        var options=SecurityPersistenceTests.Options();var c=new MySqlConnection(options.ConnectionString);await c.OpenAsync(Token);return c;
    }
    private static async Task Run(MySqlConnection c,string sql,MySqlTransaction? tx=null)
    {await using var cmd=new MySqlCommand(sql,c,tx);await cmd.ExecuteNonQueryAsync(Token);}
    private static async Task<long> Read(MySqlConnection c,string sql)
    {await using var cmd=new MySqlCommand(sql,c);return Convert.ToInt64(await cmd.ExecuteScalarAsync(Token));}
    private static async Task Initialize(MySqlConnection c)
    {
        await Run(c,"CREATE TABLE IF NOT EXISTS realmportal_trade_probe_20261220.assets (id INT PRIMARY KEY, gold BIGINT NOT NULL, online BOOL NOT NULL) ENGINE=InnoDB");
        await Run(c,"CREATE TABLE IF NOT EXISTS realmportal_tests.trade_probe_receipts (id INT PRIMARY KEY, amount BIGINT NOT NULL) ENGINE=InnoDB");
        await Run(c,"DELETE FROM realmportal_trade_probe_20261220.assets; DELETE FROM realmportal_tests.trade_probe_receipts; INSERT INTO realmportal_trade_probe_20261220.assets VALUES (1,100,0)");
    }
    [Fact] public async Task OneConnectionCommitsOrRollsBackAssetAndPortalReceiptAcrossSchemas()
    {
        await using var c=await Open();await Initialize(c);
        await using(var tx=await c.BeginTransactionAsync(Token))
        {await Run(c,"UPDATE realmportal_trade_probe_20261220.assets SET gold=70 WHERE id=1; INSERT INTO realmportal_tests.trade_probe_receipts VALUES (1,30)",tx);await tx.RollbackAsync(Token);}
        Assert.Equal(100,await Read(c,"SELECT gold FROM realmportal_trade_probe_20261220.assets WHERE id=1"));Assert.Equal(0,await Read(c,"SELECT COUNT(*) FROM realmportal_tests.trade_probe_receipts"));
        await using(var tx=await c.BeginTransactionAsync(Token))
        {await Run(c,"UPDATE realmportal_trade_probe_20261220.assets SET gold=70 WHERE id=1; INSERT INTO realmportal_tests.trade_probe_receipts VALUES (1,30)",tx);await tx.CommitAsync(Token);}
        Assert.Equal(70,await Read(c,"SELECT gold FROM realmportal_trade_probe_20261220.assets WHERE id=1"));Assert.Equal(30,await Read(c,"SELECT amount FROM realmportal_tests.trade_probe_receipts WHERE id=1"));
    }
    [Fact] public async Task OfflineFlagAndSqlTransactionDoNotExcludeALaterStaleSave()
    {
        await using var portal=await Open();await Initialize(portal);await using var simulatedNative=await Open();
        var cachedGold=await Read(simulatedNative,"SELECT gold FROM realmportal_trade_probe_20261220.assets WHERE id=1");
        Assert.Equal(0,await Read(portal,"SELECT online FROM realmportal_trade_probe_20261220.assets WHERE id=1"));
        await using(var tx=await portal.BeginTransactionAsync(Token))
        {await Run(portal,"UPDATE realmportal_trade_probe_20261220.assets SET gold=70 WHERE id=1; INSERT INTO realmportal_tests.trade_probe_receipts VALUES (1,30)",tx);await tx.CommitAsync(Token);}
        await using(var save=new MySqlCommand("UPDATE realmportal_trade_probe_20261220.assets SET gold=@cached WHERE id=1",simulatedNative)){save.Parameters.AddWithValue("@cached",cachedGold);await save.ExecuteNonQueryAsync(Token);}
        Assert.Equal(100,await Read(portal,"SELECT gold FROM realmportal_trade_probe_20261220.assets WHERE id=1"));Assert.Equal(30,await Read(portal,"SELECT amount FROM realmportal_tests.trade_probe_receipts WHERE id=1"));
    }
}
