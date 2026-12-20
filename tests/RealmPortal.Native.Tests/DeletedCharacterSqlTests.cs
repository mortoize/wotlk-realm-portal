using MySqlConnector;
using RealmPortal.Contracts;
using RealmPortal.Native.Lifecycle;
using Xunit;

namespace RealmPortal.Native.Tests;

[Collection("PortalMySql")]
public sealed class DeletedCharacterSqlTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    [Fact] public async Task ReadOnlyProjectionFiltersLiteralNamesAccountsAndPagesWithoutLeakingActiveCharacters()
    {
        var o = SecurityPersistenceTests.Options();
        // The pre-existing CI probe schema is disposable, explicitly granted and never a game schema.
        const string probe = "realmportal_trade_probe_20261220";
        await using var connection = new MySqlConnection(o.ConnectionString); await connection.OpenAsync(Token);
        async Task Run(string sql) { await using var c = new MySqlCommand(sql, connection); await c.ExecuteNonQueryAsync(Token); }
        await Run($"CREATE TABLE IF NOT EXISTS {probe}.characters (guid INT UNSIGNED PRIMARY KEY,deleteInfos_Name VARCHAR(12),deleteInfos_Account INT UNSIGNED,level TINYINT UNSIGNED,`class` TINYINT UNSIGNED,deleteDate INT UNSIGNED) ENGINE=InnoDB; CREATE TABLE IF NOT EXISTS {probe}.account (id INT UNSIGNED PRIMARY KEY,username VARCHAR(32)) ENGINE=InnoDB");
        await Run($"DELETE FROM {probe}.characters; DELETE FROM {probe}.account; INSERT INTO {probe}.account VALUES (101,'CaseOwner')");
        for (var i = 1; i <= 30; i++) await Run($"INSERT INTO {probe}.characters VALUES ({i},'Source{i}',{(i == 30 ? 999 : 101)},80,2,1797681600)");
        await Run($"INSERT INTO {probe}.characters VALUES (31,'Activehero',101,80,2,NULL)");
        var options = new NativeOptions { ConnectionString = o.ConnectionString, AuthDatabase = probe, Realms = [new() { Id = 1, CharacterDatabase = probe, WorldDatabase = probe }] };
        var reader = new DeletedCharacterReader(() => options);
        var first = await reader.Read(new("1"), Token); Assert.Equal(30, first.Total); Assert.Equal(25, first.Rows.Length); Assert.DoesNotContain(first.Rows, x => x.Guid == "31");
        var second = await reader.Read(new("1", Page: 2), Token); Assert.Equal(5, second.Rows.Length); Assert.Empty(first.Rows.Select(x => x.Guid).Intersect(second.Rows.Select(x => x.Guid)));
        Assert.Equal(30, (await reader.Read(new("1", "SOURCE"), Token)).Total);
        Assert.Equal(29, (await reader.Read(new("1", Account: "caseowner"), Token)).Total);
        Assert.Equal(29, (await reader.Read(new("1", Account: "101"), Token)).Total);
        Assert.Empty((await reader.Read(new("1", "%"), Token)).Rows);
        Assert.Equal("Source1", (await reader.Find("1", "1", Token))!.Name);
        Assert.Null(await reader.Find("1", "31", Token));
        Assert.Null((await reader.Find("1", "30", Token))!.OriginalAccountName);
        await using var count = new MySqlCommand($"SELECT COUNT(*) FROM {probe}.characters", connection); Assert.Equal(31L, Convert.ToInt64(await count.ExecuteScalarAsync(Token)));
    }
}
