using Microsoft.EntityFrameworkCore;
using RealmPortal.Native.Lifecycle;
using RealmPortal.Native.Persistence;
using Xunit;

namespace RealmPortal.Native.Tests;

[Collection("PortalMySql")]
public sealed class MigrationEvidencePersistenceTests
{
    [Fact] public async Task PrivateEvidenceDecisionAndGlobalClaimSurviveRestartAndAuditsContainNoPassword()
    {
        var token = TestContext.Current.CancellationToken; var o = SecurityPersistenceTests.Options();
        await new MySqlPortalDocumentStore(new() { SecretsKey = new string('a', 64), Realms = [new() { Id = 1, Host = "world", CharacterDatabase = "characters", WorldDatabase = "world" }] }, o).InitializeAsync(token);
        PortalDbContext Db() => new(new DbContextOptionsBuilder<PortalDbContext>().UseMySql(o.ConnectionString, new MySqlServerVersion(new Version(8, 4, 0))).Options);
        await using (var db = Db()) {
            await db.MigrationClaims.Where(x => x.SourceKey == "warmane:icecrown:0x00000000000000AB").ExecuteDeleteAsync(token);
            await db.MigrationEvidence.Where(x => db.MigrationRequests.Any(r => r.Id == x.RequestId && r.ActorKey.StartsWith("evidence-test:"))).ExecuteDeleteAsync(token);
            await db.MigrationRequests.Where(x => x.ActorKey.StartsWith("evidence-test:")).ExecuteDeleteAsync(token);
            await db.LifecyclePolicies.Where(x => x.Realm == "lifecycle-test" || x.Realm == "second").ExecuteDeleteAsync(token);
        }
        var store = new MySqlLifecycleStore(() => o); var service = MigrationEvidenceTests.Service(store);
        var draft = await MigrationEvidenceTests.Draft(store); var preview = await MigrationEvidenceTests.Upload(service, draft);
        await service.ReviewMigrationEvidenceAsync(MigrationEvidenceTests.Owner, MigrationEvidenceTests.Action(preview, "confirm"), token);
        var reopened = MigrationEvidenceTests.Service(new MySqlLifecycleStore(() => o));
        var admin = await reopened.GetMigrationEvidenceAsync(MigrationEvidenceTests.Gm, draft.Id, true, token);
        var approve = MigrationEvidenceTests.Action(admin, "approve"); await reopened.ReviewMigrationEvidenceAsync(MigrationEvidenceTests.Gm, approve, token);
        var again = MigrationEvidenceTests.Service(new MySqlLifecycleStore(() => o));
        var saved = await again.ReviewMigrationEvidenceAsync(MigrationEvidenceTests.Gm, approve, token); Assert.Equal("approved", saved.Status); Assert.Single(saved.Reviews);
        await using (var db = Db()) {
            var claim = await db.MigrationClaims.SingleAsync(x => x.RequestId == draft.Id, token); Assert.Equal(saved.PlanDigest, claim.PlanDigest); Assert.Equal("reserved", claim.Status);
            var cipher = (await db.MigrationEvidence.SingleAsync(x => x.RequestId == draft.Id, token)).Ciphertext;
            Assert.DoesNotContain("Blacksmithing", cipher); Assert.DoesNotContain(MigrationEvidenceTests.Password, cipher);
            var receipts = await db.Receipts.Where(x => x.ActorId == MigrationEvidenceTests.Owner.AccountId || x.ActorId == MigrationEvidenceTests.Gm.AccountId).ToArrayAsync(token);
            Assert.Contains(receipts, x => x.Action == "migration-approve"); Assert.DoesNotContain(receipts, x => (x.ContextJson ?? "").Contains(MigrationEvidenceTests.Password));
            // Test cleanup preserves the FK/claim ordering used by operators; never erase production tombstones.
            await db.MigrationClaims.Where(x => x.RequestId == draft.Id).ExecuteDeleteAsync(token);
            await db.MigrationEvidence.Where(x => x.RequestId == draft.Id).ExecuteDeleteAsync(token);
            await db.MigrationRequests.Where(x => x.Id == draft.Id).ExecuteDeleteAsync(token);
        }
    }
}
