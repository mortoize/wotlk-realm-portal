using Microsoft.EntityFrameworkCore;
using RealmPortal.Contracts;
using RealmPortal.Native.Lifecycle;
using RealmPortal.Native.Persistence;
using Xunit;

namespace RealmPortal.Native.Tests;

[Collection("PortalMySql")]
public sealed class CharacterLifecyclePersistenceTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private static PortalDbContext Db(PortalDataOptions o) => new(new DbContextOptionsBuilder<PortalDbContext>().UseMySql(o.ConnectionString, new MySqlServerVersion(new Version(8, 4, 0))).Options);
    [Fact] public async Task PoliciesRequestsAndPreviewsSurviveReopenWithAuditAndAtomicAccountLimit()
    {
        var o = SecurityPersistenceTests.Options();
        await new MySqlPortalDocumentStore(new() { SecretsKey = new string('a', 64), Realms = [new() { Id = 1, Host = "world", CharacterDatabase = "characters", WorldDatabase = "world" }] }, o).InitializeAsync(Token);
        await using (var db = Db(o)) {
            await db.LifecyclePolicies.Where(x => x.Realm == "lifecycle-test").ExecuteDeleteAsync(Token);
            await db.MigrationRequests.Where(x => x.Realm == "lifecycle-test").ExecuteDeleteAsync(Token);
            await db.RestorePreviews.Where(x => x.Realm == "lifecycle-test").ExecuteDeleteAsync(Token);
            await db.Receipts.Where(x => x.ActorId == CharacterLifecycleTests.Player.AccountId || x.ActorId == CharacterLifecycleTests.Admin.AccountId).ExecuteDeleteAsync(Token);
        }
        var service = CharacterLifecycleTests.Service(new MySqlLifecycleStore(() => o), new());
        var policy = await service.SaveLifecyclePolicyAsync(CharacterLifecycleTests.Admin, CharacterLifecycleTests.Enabled(), Token);
        var request = new MigrationDraftRequest("persistent", "lifecycle-test", "Icecrown", "Sourcehero");
        var first = await service.CreateMigrationDraftAsync(CharacterLifecycleTests.Player, request, Token);
        var reopened = CharacterLifecycleTests.Service(new MySqlLifecycleStore(() => o), new());
        Assert.Equal(policy.Revision, (await reopened.GetLifecycleOptionsAsync(CharacterLifecycleTests.Player, "lifecycle-test", Token)).Policy.Revision);
        Assert.Equal(first.Id, (await reopened.CreateMigrationDraftAsync(CharacterLifecycleTests.Player, request, Token)).Id);
        var page = await reopened.GetMigrationRequestsAsync(CharacterLifecycleTests.Admin, new("lifecycle-test", "SOURCEHERO"), true, Token); Assert.Equal(first.Id, Assert.Single(page.Rows).Id);
        await Assert.ThrowsAsync<DemoException>(() => reopened.CreateMigrationDraftAsync(CharacterLifecycleTests.Player, request with { RequestId = "over-quota" }, Token));
        await reopened.ExecuteMigrationActionAsync(CharacterLifecycleTests.Player, new(first.Id, "cancel"), Token);
        var preview = await reopened.PreviewCharacterRestoreAsync(CharacterLifecycleTests.Admin, new("lifecycle-test", "401"), Token);
        await using (var db = Db(o)) {
            Assert.Equal("cancelled", (await db.MigrationRequests.SingleAsync(x => x.Id == first.Id, Token)).Status);
            Assert.Equal(preview.Id, (await db.RestorePreviews.SingleAsync(x => x.Id == preview.Id, Token)).Id);
            Assert.Equal(3, await db.Receipts.CountAsync(x => x.ActorId == CharacterLifecycleTests.Player.AccountId || x.ActorId == CharacterLifecycleTests.Admin.AccountId, Token));
        }
        Assert.Equal(policy.Revision, (await reopened.SaveLifecyclePolicyAsync(CharacterLifecycleTests.Admin, CharacterLifecycleTests.Enabled(), Token)).Revision);
        await Assert.ThrowsAsync<DemoException>(() => reopened.SaveLifecyclePolicyAsync(CharacterLifecycleTests.Admin, CharacterLifecycleTests.Enabled() with { Policy = policy }, Token));
        var attempts = Enumerable.Range(0, 2).Select(async i => { try { await reopened.CreateMigrationDraftAsync(CharacterLifecycleTests.Player, request with { RequestId = "race-" + i }, Token); return true; } catch (DemoException) { return false; } });
        Assert.Equal(1, (await Task.WhenAll(attempts)).Count(x => x));
    }
}
