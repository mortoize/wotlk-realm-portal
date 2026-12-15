using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using RealmPortal.Contracts;
using RealmPortal.Native;
using RealmPortal.Native.Persistence;
using Xunit;

namespace RealmPortal.Native.Tests;

[CollectionDefinition("PortalMySql", DisableParallelization = true)]
public sealed class PortalMySqlCollection;

[Collection("PortalMySql"), Trait("Category", "MySql")]
public sealed class PortalPersistenceTests
{
    [Fact]
    public async Task MySqlWelcomeSettingsPersistLocalizedMessagesAndExplicitConnectionHost()
    {
        await Reset();var store=new MySqlPortalDocumentStore(Native,Options());await store.InitializeAsync(Token);
        await store.UpdateAsync(doc=>{doc.Settings=doc.Settings with{Welcome=new(Messages:new(){{"hu","Szia"},{"en","Hello"}},RealmListHost:"wow.example.test")};},Token);
        var reloaded=new MySqlPortalDocumentStore(Native,Options());var welcome=(await reloaded.ReadAsync(true,Token)).Settings.Welcome;
        Assert.NotNull(welcome);Assert.Equal("wow.example.test",welcome.RealmListHost);Assert.Equal("Szia",WelcomeRules.Message(welcome,"hu"));Assert.Equal("Hello",WelcomeRules.Message(welcome,"ru"));Assert.Equal("3.3.5a (12340)",welcome.ClientVersion);
    }
    [Fact]
    public async Task MySqlOperationLogRetainsHistoryAndPagesBeyondBootstrapLimit()
    {
        await Reset();var store=new MySqlPortalDocumentStore(Native,Options());await store.InitializeAsync(Token);var at=DateTimeOffset.Parse("2026-01-01T12:00:00Z");
        await store.UpdateAsync(doc=>
        {
            for(var i=0;i<130;i++)doc.Receipts["42:operation-"+i.ToString("000")]=new("42","operation-"+i.ToString("000"),"private-request-fingerprint","1","999","Race Change","",i%2==0?"accepted":"unknown","Native result",at.AddSeconds(i%3));
            doc.Receipts["foreign"]=new("43","foreign","hidden-hash","2","500","Unstuck","private other realm","accepted","Hidden",at);
            for(var i=0;i<2505;i++)doc.Audit.Add(new("1",new("GM","SaveSettings","optional reason "+i,"Saved",at.AddSeconds(i))));
            doc.Audit.Add(new("global",new("GLOBAL","SaveSettings","global settings","Saved",at)));
            doc.Audit.Add(new("2",new("FOREIGN","Unstuck","hidden other realm","Hidden",at)));
        },Token);
        await store.UpdateAsync(doc=>doc.Audit.Add(new("1",new("GM","SaveSettings","latest","Saved",at.AddHours(1)))),Token);
        var first=await store.QueryLogAsync(new(PageSize:25),["1"],false,Token);var second=await store.QueryLogAsync(new(Page:2,PageSize:25),["1"],false,Token);
        Assert.Equal(130,first.Total);Assert.Equal(6,first.Pages);Assert.Equal(25,second.Rows.Length);Assert.Empty(first.Rows.Select(r=>r.Id).Intersect(second.Rows.Select(r=>r.Id)));Assert.All(second.Rows,r=>{Assert.Equal("1",r.RealmId);Assert.Equal("42",r.ActorId);Assert.Equal("999",r.CharacterId);Assert.Equal("",r.Reason);Assert.NotNull(r.RequestId);});
        Assert.Equal(6,(await store.QueryLogAsync(new(Page:999,PageSize:25),["1"],false,Token)).Page);
        var accepted=await store.QueryLogAsync(new(Status:"accepted",Search:"race change",PageSize:50),["1"],false,Token);Assert.Equal(65,accepted.Total);Assert.All(accepted.Rows,r=>Assert.Equal("accepted",r.Status));
        Assert.Equal(43,(await store.QueryLogAsync(new(From:at.AddSeconds(1),To:at.AddSeconds(1)),["1"],false,Token)).Total);
        var audit=await store.QueryLogAsync(new(Kind:"audit",PageSize:50),["1"],false,Token);Assert.Equal(2506,audit.Total);Assert.DoesNotContain(audit.Rows,r=>r.Actor is "GLOBAL" or "FOREIGN");Assert.Equal(2507,(await store.QueryLogAsync(new(Kind:"audit"),["1"],true,Token)).Total);
        Assert.Equal(2506,(await store.QueryLogAsync(new(Kind:"audit",Search:"SaveSettings"),["1"],false,Token)).Total);
        Assert.DoesNotContain("private-request-fingerprint",System.Text.Json.JsonSerializer.Serialize(first));Assert.Equal(2508,(await store.ReadAsync(token:Token)).Audit.Count);
    }
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private static readonly NativeOptions Native = new() { AuthDatabase = "acore_auth", SecretsKey = new string('a', 64), PortalTitle = "Original portal", Realms = [new() { Id = 1, Host = "world", CharacterDatabase = "characters", WorldDatabase = "world", SoapUsername = "SOAP" }] };
    private static string Connection
    {
        get
        {
            var value = Environment.GetEnvironmentVariable("PORTAL_TEST_MYSQL");
            Assert.SkipWhen(string.IsNullOrEmpty(value), "Start compose.persistence-test.yaml and set PORTAL_TEST_MYSQL.");
            var parsed = new MySqlConnectionStringBuilder(value);
            Assert.Equal("realmportal_tests", parsed.Database);
            Assert.Contains(parsed.Server, new[] { "127.0.0.1", "localhost" });
            Assert.Equal((uint)17831, parsed.Port);
            return value!;
        }
    }
    private static PortalDataOptions Options(string legacy = "") => new() { ConnectionString = Connection, ApplyMigrations = true, LegacyJsonPath = legacy };
    private static PortalDbContext Context() => new(new DbContextOptionsBuilder<PortalDbContext>().UseMySql(Connection, new MySqlServerVersion(new Version(8, 4, 0))).Options);
    private static async Task Reset()
    {
        await using var db = Context();
        await db.Database.MigrateAsync(Token);
        await db.Receipts.ExecuteDeleteAsync(Token); await db.Audit.ExecuteDeleteAsync(Token); await db.Secrets.ExecuteDeleteAsync(Token);
        await db.Realms.ExecuteDeleteAsync(Token); await db.Prices.ExecuteDeleteAsync(Token); await db.Services.ExecuteDeleteAsync(Token);
        await db.Providers.ExecuteDeleteAsync(Token); await db.Configurations.ExecuteDeleteAsync(Token);
    }

    [Fact]
    public async Task MySqlPortalStateImportsLegacyJournalOnceAndPreservesEncryptedSecrets()
    {
        await Reset();
        var path = Path.Combine(Path.GetTempPath(), "portal-import-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var sourceOptions = new NativeOptions { StatePath = path, SecretsKey = Native.SecretsKey, PortalTitle = Native.PortalTitle, Realms = Native.Realms };
            var source = new NativePortalState(sourceOptions);
            var at = DateTimeOffset.UnixEpoch.AddTicks(1234567);
            await source.Update(d =>
            {
                d.Settings = d.Settings with { Revision = 7, PortalTitle = "Imported portal", TradeFee = "1234567890123456789012345" };
                d.Secrets["1"] = source.Protect("soap-secret");
                d.Receipts["42:reqA"] = new("42", "reqA", "hash", "1", "99", "Unstuck", "User reason", "accepted", "Accepted", at);
                d.Audit.Add(new("1", new("GM", "Unstuck", "Unchanged reason", "Accepted", at)));
            }, Token);
            var original = await File.ReadAllBytesAsync(path, Token);
            var sql = new MySqlPortalDocumentStore(Native, Options(path));
            var saved = await sql.ReadAsync(token: Token);
            Assert.Equal(7, saved.Settings.Revision); Assert.Equal("Imported portal", saved.Settings.PortalTitle);
            Assert.Equal("1234567890123456789012345", saved.Settings.TradeFee);
            Assert.Equal(at, saved.Receipts["42:reqA"].At); Assert.Equal(at, Assert.Single(saved.Audit).Line.At);
            Assert.Equal("soap-secret", source.Unprotect(saved.Secrets["1"]));
            Assert.Equal((await source.Read(Token)).Settings.Providers.Select(p => p.Id), saved.Settings.Providers.Select(p => p.Id));
            await using var db = Context();
            Assert.Equal(Convert.ToHexString(SHA256.HashData(original)), (await db.Configurations.SingleAsync(Token)).LegacyImportSha256);
            Assert.DoesNotContain("soap-secret", (await db.Secrets.SingleAsync(Token)).Ciphertext);
            await sql.UpdateAsync(d => d.Settings = d.Settings with { PortalTitle = "SQL wins" }, Token);
            Assert.Equal("SQL wins", (await new MySqlPortalDocumentStore(Native, Options(path)).ReadAsync(token: Token)).Settings.PortalTitle);
            Assert.Equal(original, await File.ReadAllBytesAsync(path, Token));
        }
        finally { File.Delete(path); File.Delete(path + ".pending"); }
    }

    [Fact]
    public async Task MySqlPortalStateSerializesWritersAndRejectsStaleSettings()
    {
        await Reset();
        var a = new MySqlPortalDocumentStore(Native, Options()); var b = new MySqlPortalDocumentStore(Native, Options());
        await a.InitializeAsync(Token); await b.InitializeAsync(Token);
        async Task<int> Save(MySqlPortalDocumentStore store, string title)
        {
            try { await store.UpdateAsync(d => { if (d.Settings.Revision != 1) throw new DemoException("stale", 409); d.Settings = d.Settings with { Revision = 2, PortalTitle = title }; }, Token); return 200; }
            catch (DemoException e) { return e.StatusCode; }
        }
        var results = await Task.WhenAll(Save(a, "First"), Save(b, "Second"));
        Assert.Equal(new[] { 200, 409 }, results.Order());
        Assert.Equal(2, (await a.ReadAsync(token: Token)).Settings.Revision);
        await Task.WhenAll(Enumerable.Range(0, 12).Select(i => (i % 2 == 0 ? a : b).UpdateAsync(d => d.Receipts["1:r" + i] = new("1", "r" + i, "hash", "1", "9", "rename", "reason", "accepted", "ok", DateTimeOffset.UnixEpoch), Token)));
        Assert.Equal(12, (await b.ReadAsync(token: Token)).Receipts.Count);
    }

    [Fact]
    public async Task MySqlPortalStateRollsBackRejectedChanges()
    {
        await Reset(); var store = new MySqlPortalDocumentStore(Native, Options()); await store.InitializeAsync(Token);
        await Assert.ThrowsAsync<DemoException>(() => store.UpdateAsync(d =>
        {
            d.Settings = d.Settings with { PortalTitle = "Must not persist" }; d.Secrets["bad"] = "bad";
            d.Receipts["1:bad"] = new("1", "bad", "hash", "1", "9", "rename", "reason", "accepted", "ok", DateTimeOffset.UnixEpoch);
            d.Audit.Add(new("1", new("GM", "bad", "bad", "bad", DateTimeOffset.UnixEpoch))); throw new DemoException("Reject");
        }, Token));
        var after = await new MySqlPortalDocumentStore(Native, Options()).ReadAsync(token: Token);
        Assert.Equal("Original portal", after.Settings.PortalTitle); Assert.Empty(after.Secrets); Assert.Empty(after.Receipts); Assert.Empty(after.Audit);
        await using var db = Context(); Assert.Equal(0, (await db.Configurations.SingleAsync(Token)).Version);
    }

    [Fact]
    public async Task MySqlPortalStateReopensAndDoesNotAliasReturnedSettings()
    {
        await Reset(); var store = new MySqlPortalDocumentStore(Native, Options());
        await store.UpdateAsync(d => d.Settings = d.Settings with { Prices = new(d.Settings.Prices) { ["ff"] = "999" }, Policies = new(RewardTimeZone: "Europe/Budapest", RewardResetHour: 4, ProfessionTargetSkill: 375, DailyRewardAmount:7) }, Token);
        var state = await store.ReadAsync(token: Token); state.Settings.Prices["ff"] = "lost";
        var reopened = await new MySqlPortalDocumentStore(Native, Options()).ReadAsync(true, Token);
        Assert.Equal("999", reopened.Settings.Prices["ff"]); Assert.Equal("Europe/Budapest", reopened.Settings.Policies!.RewardTimeZone);
        Assert.Equal(4, reopened.Settings.Policies.RewardResetHour); Assert.Equal(375, reopened.Settings.Policies.ProfessionTargetSkill);Assert.Equal(7,reopened.Settings.Policies.DailyRewardAmount);
        Assert.Empty(reopened.Receipts); Assert.Empty(reopened.Audit);
    }

    [Fact]
    public async Task MySqlPortalStatePreservesCaseSensitiveRequestsAndDuplicateAuditFacts()
    {
        await Reset(); var store = new MySqlPortalDocumentStore(Native, Options()); var at = DateTimeOffset.UnixEpoch.AddTicks(1111111);
        await store.UpdateAsync(d =>
        {
            foreach (var request in new[] { "reqA", "reqa" }) d.Receipts["1:" + request] = new("1", request, "hash", "1", "9", "rename", "reason", "accepted", "ok", at);
            for (var i = 0; i < 2; i++) d.Audit.Add(new("1", new("GM", "Same action", "Same reason", "Same result", at)));
        }, Token);
        await store.UpdateAsync(d => d.Settings = d.Settings with { PortalTitle = "Update" }, Token);
        var after = await store.ReadAsync(token: Token); Assert.Equal(2, after.Receipts.Count); Assert.Equal(2, after.Audit.Count); Assert.All(after.Audit, a => Assert.Equal(at, a.Line.At));
        await using var db = Context(); Assert.Equal(2, await db.Audit.CountAsync(Token));
    }

    [Fact]
    public async Task MySqlPortalStateUniqueReceiptFailureRollsBackEntireTransaction()
    {
        await Reset(); var store = new MySqlPortalDocumentStore(Native, Options());
        var receipt = new NativeReceipt("1", "same", "hash", "1", "9", "rename", "reason", "accepted", "ok", DateTimeOffset.UnixEpoch);
        await store.UpdateAsync(d => d.Receipts["1:same"] = receipt, Token);
        await Assert.ThrowsAsync<DbUpdateException>(() => store.UpdateAsync(d => { d.Settings = d.Settings with { PortalTitle = "Lost" }; d.Receipts["different-key"] = receipt; }, Token));
        var after = await store.ReadAsync(token: Token); Assert.Equal("Original portal", after.Settings.PortalTitle); Assert.Single(after.Receipts);
    }

    [Fact]
    public async Task MySqlPortalStateDoesNotFallbackToLegacyJsonOnDatabaseFailure()
    {
        var options = Options(); var connection = new MySqlConnectionStringBuilder(options.ConnectionString) { Port = 1, ConnectionTimeout = 1 }; options.ConnectionString = connection.ConnectionString;
        await Assert.ThrowsAsync<MySqlException>(() => new MySqlPortalDocumentStore(Native, options).ReadAsync(token: Token));
    }
}

public sealed class AdminPolicyValidationTests
{
    [Theory]
    [InlineData("acore_auth")]
    [InlineData("characters")]
    [InlineData("world")]
    [InlineData("mysql")]
    [InlineData("information_schema")]
    [InlineData("performance_schema")]
    [InlineData("sys")]
    public void PortalDatabaseCannotBeAGameDatabase(string database) => Assert.Throws<InvalidOperationException>(() => new PortalDataOptions { ConnectionString = "Server=localhost;User=portal;Database=" + database }.Validate(new() { Realms = [new() { CharacterDatabase = "characters", WorldDatabase = "world" }] }));
    [Fact]
    public void AdminPolicyBoundariesRejectInvalidConfiguration()
    {
        AdminPolicyRules.Validate(new(RewardResetHour: 0, UnstuckCooldownMinutes: 0, ProfessionTargetSkill: 75));
        AdminPolicyRules.Validate(new(RewardTimeZone: "Europe/Budapest", RewardResetHour: 23, UnstuckCooldownMinutes: 10080));
        foreach (var p in new[] { new PortalPolicies(RewardResetHour: -1), new(RewardResetHour: 24), new(UnstuckCooldownMinutes: -1), new(UnstuckCooldownMinutes: 10081), new(ProfessionTargetSkill: 451), new(RewardTimeZone: "not/a/timezone") }) Assert.Throws<DemoException>(() => AdminPolicyRules.Validate(p));
    }
}

public sealed class NativeRequestFingerprintTests
{
    [Fact]
    public void OptionalCommandFieldsPreservePreviouslyStoredFingerprints()
    {
        var request = new CommandRequest("legacy-request", DemoOperation.CharacterAction, "1", "4", "rename", "quote-1", Reason: "Original reason");
        var legacy = new { request.RequestId, request.Operation, request.RealmId, request.CharacterId, request.Value, request.QuoteId, request.Amount, request.Reason, request.Level, request.FastForward, Settings = (object?)null, request.ExpectedRevision, request.Credentials };
        var expected = Convert.ToHexString(SHA256.HashData(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(legacy)));
        Assert.Equal(expected, NativeRequestFingerprint.Hash(request));
        Assert.NotEqual(expected, NativeRequestFingerprint.Hash(request with { ProviderCredentials = [new("paypal", "new-secret")] }));
    }
    [Fact]
    public void LegacySettingsProviderShapeRetainsItsOriginalFingerprint()
    {
        var settings = new AdminSettings([], new(), new(), [new("paypal", "PayPal", false, "Unavailable")], false, "server-day", "0", 48, "dalaran", "");
        var request = new CommandRequest("legacy-settings", DemoOperation.SaveSettings, Settings: settings);
        var legacySettings = new { settings.Realms, settings.Prices, settings.Services, Providers = new[] { new { Id = "paypal", Name = "PayPal", Enabled = false, Status = "Unavailable" } }, settings.AutomaticRewards, settings.ClaimExpiry, settings.TradeFee, settings.ListingHours, settings.Theme, settings.ThemeManifest, settings.Revision, settings.PortalTitle, settings.RegistrationEnabled };
        var legacy = new { request.RequestId, request.Operation, request.RealmId, request.CharacterId, request.Value, request.QuoteId, request.Amount, request.Reason, request.Level, request.FastForward, Settings = legacySettings, request.ExpectedRevision, request.Credentials };
        Assert.Equal(Convert.ToHexString(SHA256.HashData(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(legacy))), NativeRequestFingerprint.Hash(request));
        Assert.NotEqual(NativeRequestFingerprint.Hash(request), NativeRequestFingerprint.Hash(request with { Settings = settings with { Policies = new(RewardResetHour: 4) } }));
        Assert.NotEqual(NativeRequestFingerprint.Hash(request), NativeRequestFingerprint.Hash(request with { Settings = settings with { Welcome = new(RealmListHost:"wow.example.test") } }));
    }
}
