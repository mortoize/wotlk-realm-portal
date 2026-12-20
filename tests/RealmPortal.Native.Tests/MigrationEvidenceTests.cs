using System.Security.Cryptography;
using System.Text.Json;
using Jose;
using RealmPortal.Contracts;
using RealmPortal.Native.Lifecycle;
using RealmPortal.Native.Security;
using Xunit;

namespace RealmPortal.Native.Tests;

public sealed class MigrationEvidenceTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    internal const string Password = "fixture-password-only";
    internal static readonly PortalActor Owner = new("evidence-test", "78101", "SOURCEOWNER", false), Other = new("evidence-test", "78102", "OTHER", false), Gm = new("evidence-test", "78999", "REVIEWER", true);
    internal static readonly byte[] Key = RandomNumberGenerator.GetBytes(32);
    internal static MigrationEvidenceService Service(IMigrationEvidenceStore store, bool synthetic = true, TimeProvider? clock = null) {
        var protector = new SecurityProtector(Key);
        return new(store, new CharacterLifecycleTests.SourceReader(), Authorize, protector.Protect, protector.Unprotect, clock ?? TimeProvider.System, synthetic);
    }
    private static Task Authorize(PortalActor actor, string realm, bool admin, CancellationToken token) { token.ThrowIfCancellationRequested(); if (realm is not ("lifecycle-test" or "second") || admin && !actor.IsAdmin) throw new DemoException("Denied", 403); return Task.CompletedTask; }
    internal static async Task<MigrationRequestInfo> Draft(ILifecycleStore store, PortalActor? actor = null, string realm = "lifecycle-test", string name = "Sourcehero") {
        var service = new CharacterLifecycleService(store, new CharacterLifecycleTests.SourceReader(), new CharacterLifecycleTests.DeletedReader(), Authorize, TimeProvider.System);
        var policy = await store.Policy(realm, Token);
        if (!policy.MigrationEnabled) await service.SaveLifecyclePolicyAsync(Gm, new(Guid.NewGuid().ToString("N"), new(realm, MigrationEnabled: true, SourceRealms: ["Icecrown"], AccountLimit: 10)), Token);
        return await service.CreateMigrationDraftAsync(actor ?? Owner, new(Guid.NewGuid().ToString("N"), realm, "Icecrown", name), Token);
    }
    internal static MigrationPayload Payload(MigrationRequestInfo draft, MigrationCapture capture, string guid = "0x00000000000000AB") => new(1, draft.Id, capture.Code, new(guid, "Icecrown", draft.SourceName, 80, "Human", "Paladin", "Male"), DateTimeOffset.UtcNow,
        MigrationPackageReader.SectionKeys.Select(key => new MigrationPayloadSection(key, key == "combat-pets" ? "not-applicable" : "complete", DateTimeOffset.UtcNow, key switch {
            "equipment" => [JsonSerializer.SerializeToElement(new { itemId = 50730, count = 1, instance = "gear-one", slot = 15, itemString = "item:50730:0:0:0:0:0:0:0:80" })],
            "professions" => [JsonSerializer.SerializeToElement(new { name = "Blacksmithing", skill = 436, recipes = new[] { 2018 } })],
            "completed-quests" => [JsonSerializer.SerializeToElement(783)],
            "achievements" => [JsonSerializer.SerializeToElement(new { id = 6, criteria = new[] { new { id = 1, quantity = 1 } } })],
            _ => []
        })).ToArray(), true);
    internal static string Encrypt(MigrationPayload payload) => JWT.Encode(MigrationPackageReader.Canonical(payload), Password, JweAlgorithm.PBES2_HS512_A256KW, JweEncryption.A256GCM, extraHeaders: new Dictionary<string, object> { ["typ"] = MigrationPackageReader.MediaType, ["p2c"] = MigrationPackageReader.Iterations }, settings: MigrationPackageReader.JoseSettings);
    internal static MigrationEvidenceAction Action(MigrationEvidenceView view, string action, string? request = null) => new(request ?? Guid.NewGuid().ToString("N"), view.Id, view.Revision, view.PlanDigest, action, AcceptReportedIdentity: action == "approve");
    internal static async Task<MigrationEvidenceView> Upload(MigrationEvidenceService service, MigrationRequestInfo draft, PortalActor? actor = null) {
        var capture = await service.StartMigrationCaptureAsync(actor ?? Owner, new(draft.Id), Token);
        return await service.UploadMigrationEvidenceAsync(actor ?? Owner, new(draft.Id, Encrypt(Payload(draft, capture)), Password, "Newhero"), Token);
    }
    [Fact] public async Task EncryptedIntakePreviewAndManualReviewNeverExecuteOrAuthenticateReportedIdentity()
    {
        var store = new MemoryLifecycleStore(); var service = Service(store); var draft = await Draft(store);
        var capture = await service.StartMigrationCaptureAsync(Owner, new(draft.Id), Token); var envelope = Encrypt(Payload(draft, capture));
        var input = new MigrationEvidenceUpload(draft.Id, envelope, Password, "Newhero");
        Assert.Equal(capture, await service.StartMigrationCaptureAsync(Owner, new(draft.Id), Token));
        await Assert.ThrowsAsync<DemoException>(() => service.UploadMigrationEvidenceAsync(Owner, input with { Password = "wrong-password" }, Token));
        Assert.Empty((await service.GetMigrationEvidenceAsync(Owner, draft.Id, token: Token)).Sections);
        var preview = await service.UploadMigrationEvidenceAsync(Owner, input, Token);
        Assert.True(preview.CanConfirm); Assert.All(preview.Sections, x => Assert.Equal("reported", x.Trust)); Assert.All(preview.Comparisons, x => Assert.Equal("match", x.Result));
        Assert.False(preview.CanExecute); Assert.Equal(14, preview.Sections.Length);
        Assert.Equal(preview.PlanDigest, (await service.UploadMigrationEvidenceAsync(Owner, input, Token)).PlanDigest);
        Assert.Equal(404, (await Assert.ThrowsAsync<DemoException>(() => service.GetMigrationEvidenceAsync(Other, draft.Id, token: Token))).StatusCode);
        await Assert.ThrowsAsync<DemoException>(() => service.GetMigrationEvidenceAsync(Owner, draft.Id, true, Token));
        var section = await service.GetMigrationSectionAsync(Gm, draft.Id, "professions", admin: true, token: Token); Assert.Equal(436, Assert.Single(section.Rows).GetProperty("skill").GetInt32());
        var confirm = Action(preview, "confirm"); var confirmed = await service.ReviewMigrationEvidenceAsync(Owner, confirm, Token);
        Assert.Equal("review-pending", confirmed.Status); Assert.Equal(confirmed.Revision, (await service.ReviewMigrationEvidenceAsync(Owner, confirm, Token)).Revision);
        await Assert.ThrowsAsync<DemoException>(() => service.ReviewMigrationEvidenceAsync(Owner, confirm with { Reason = "changed" }, Token));
        var admin = await service.GetMigrationEvidenceAsync(Gm, draft.Id, true, Token); Assert.Null(admin.Capture); Assert.True(admin.CanApprove);
        await Assert.ThrowsAsync<DemoException>(() => service.ReviewMigrationEvidenceAsync(Gm, Action(admin, "approve") with { AcceptReportedIdentity = false }, Token));
        var approved = await service.ReviewMigrationEvidenceAsync(Gm, Action(admin, "approve"), Token);
        Assert.Equal("approved", approved.Status); Assert.False(approved.CanExecute); Assert.True(Assert.Single(approved.Reviews).AcceptedReportedIdentity); Assert.Equal("", Assert.Single(approved.Reviews).Reason);
        var stored = await store.ReadEvidence(draft.Id, Token); Assert.DoesNotContain("Blacksmithing", stored!.Evidence!.Ciphertext); Assert.DoesNotContain(Password, stored.Evidence.Ciphertext);
    }
    [Fact] public async Task ConflictsAndPolicyChangesPreventConfirmationAndOldApproval()
    {
        var store = new MemoryLifecycleStore(); var service = Service(store); var draft = await Draft(store);
        var capture = await service.StartMigrationCaptureAsync(Owner, new(draft.Id), Token); var payload = Payload(draft, capture);
        var preview = await service.UploadMigrationEvidenceAsync(Owner, new(draft.Id, Encrypt(payload with { Source = payload.Source with { Level = 79 } }), Password, "Newhero"), Token);
        Assert.Contains(preview.Comparisons, x => x.Result == "conflict"); Assert.False(preview.CanConfirm);
        await Assert.ThrowsAsync<DemoException>(() => service.ReviewMigrationEvidenceAsync(Owner, Action(preview, "confirm"), Token));
        var second = await Draft(store, name: "Otherhero"); preview = await Upload(service, second); await service.ReviewMigrationEvidenceAsync(Owner, Action(preview, "confirm"), Token);
        var p = await store.Policy("lifecycle-test", Token); await store.SavePolicy(Gm, new("changed", p with { MaximumLevel = 79 }), Token);
        var stale = await service.GetMigrationEvidenceAsync(Gm, second.Id, true, Token); Assert.False(stale.CanApprove);
        await Assert.ThrowsAsync<DemoException>(() => service.ReviewMigrationEvidenceAsync(Gm, Action(stale, "approve"), Token));
        var rejected = await service.ReviewMigrationEvidenceAsync(Gm, Action(stale, "reject"), Token); Assert.Equal("rejected", rejected.Status); Assert.False(rejected.CanExecute);
    }
    [Fact] public async Task GlobalReservationSpansAccountsAndDestinationRealmsAndCancellationReleasesOnlyUnconsumedClaims()
    {
        var store = new MemoryLifecycleStore(); var service = Service(store);
        var first = await Draft(store); var second = await Draft(store, Other, "second");
        foreach (var (draft, actor) in new[] { (first, Owner), (second, Other) }) { var preview = await Upload(service, draft, actor); await service.ReviewMigrationEvidenceAsync(actor, Action(preview, "confirm"), Token); }
        var a = await service.GetMigrationEvidenceAsync(Gm, first.Id, true, Token); var b = await service.GetMigrationEvidenceAsync(Gm, second.Id, true, Token);
        async Task<bool> TryApprove(MigrationEvidenceView view) { try { await service.ReviewMigrationEvidenceAsync(Gm, Action(view, "approve"), Token); return true; } catch (DemoException) { return false; } }
        var outcomes = await Task.WhenAll(TryApprove(a), TryApprove(b)); Assert.Single(outcomes, x => x);
        var winner = outcomes[0] ? first : second; var loser = outcomes[0] ? b : a;
        await store.Cancel(outcomes[0] ? Owner : Other, winner.Id, Token);
        Assert.True(await TryApprove(loser));
        await store.EditEvidence(loser.Id, "warmane:icecrown:0x00000000000000AB", change => { Assert.Single(change.Claims).Status = "consumed"; return true; }, Token);
        await Assert.ThrowsAsync<DemoException>(() => store.Cancel(outcomes[0] ? Other : Owner, loser.Id, Token));
        await store.EditEvidence(loser.Id, "warmane:icecrown:0x00000000000000AB", change => { Assert.Equal("consumed", Assert.Single(change.Claims).Status); return true; }, Token);
    }
    [Fact] public async Task IntakeIsBoundToCaptureAndRejectsPlaintextMissingSectionsAndNativeSyntheticFixtures()
    {
        var store = new MemoryLifecycleStore(); var service = Service(store); var draft = await Draft(store); var capture = await service.StartMigrationCaptureAsync(Owner, new(draft.Id), Token); var payload = Payload(draft, capture);
        foreach (var bad in new[] { payload with { CaptureCode = "other" }, payload with { Sections = payload.Sections[..^1] }, payload with { Version = 2 } }) await Assert.ThrowsAsync<DemoException>(() => service.UploadMigrationEvidenceAsync(Owner, new(draft.Id, Encrypt(bad), Password, "Newhero"), Token));
        Assert.Throws<DemoException>(() => MigrationPackageReader.Open(MigrationPackageReader.Canonical(payload), Password));
        Assert.Equal(409, (await Assert.ThrowsAsync<DemoException>(() => Service(store, false).UploadMigrationEvidenceAsync(Owner, new(draft.Id, Encrypt(payload), Password, "Newhero"), Token))).StatusCode);
    }
    [Fact] public async Task AccountQuotaIncludesUploadedRequestsBeforeAnotherPublicFetch()
    {
        var store = new MemoryLifecycleStore(); var service = Service(store); var draft = await Draft(store); await Upload(service, draft);
        var policy = await store.Policy("lifecycle-test", Token); await store.SavePolicy(Gm, new("quota", policy with { AccountLimit = 1 }), Token);
        var reader = new CharacterLifecycleTests.SourceReader();
        var lifecycle = new CharacterLifecycleService(store, reader, new CharacterLifecycleTests.DeletedReader(), Authorize, TimeProvider.System);
        await Assert.ThrowsAsync<DemoException>(() => lifecycle.CreateMigrationDraftAsync(Owner, new("new-request", "lifecycle-test", "Icecrown", "Otherhero"), Token));
        Assert.Equal(0, reader.Calls);
    }
    private sealed class Clock : TimeProvider { public DateTimeOffset Now = DateTimeOffset.UtcNow; public override DateTimeOffset GetUtcNow() => Now; }
    [Fact] public async Task NumericEvidenceTextIsBoundedBeforeItCanReachTheBrowser()
    {
        var store = new MemoryLifecycleStore(); var service = Service(store); var draft = await Draft(store); var capture = await service.StartMigrationCaptureAsync(Owner, new(draft.Id), Token);
        var payload = Payload(draft, capture); var number = JsonDocument.Parse("1e" + new string('1', 100));
        payload.Sections[0] = payload.Sections[0] with { Entries = [JsonSerializer.SerializeToElement(new { itemId = 50730, count = 1, instance = "gear-one", slot = 15, observedValue = number.RootElement })] };
        Assert.Throws<DemoException>(() => MigrationPackageReader.Open(Encrypt(payload), Password));
        Assert.Empty((await service.GetMigrationEvidenceAsync(Owner, draft.Id, token: Token)).Sections);
    }
    [Fact] public async Task PasswordAttemptsArePersistentAndWindowResetDoesNotLoseTheCapture()
    {
        var store = new MemoryLifecycleStore(); var clock = new Clock(); var service = Service(store, clock: clock); var draft = await Draft(store);
        var capture = await service.StartMigrationCaptureAsync(Owner, new(draft.Id), Token); var input = new MigrationEvidenceUpload(draft.Id, Encrypt(Payload(draft, capture)), "wrong-password", "Newhero");
        for (var n = 0; n < 10; n++) await Assert.ThrowsAsync<DemoException>(() => service.UploadMigrationEvidenceAsync(Owner, input, Token));
        Assert.Equal(429, (await Assert.ThrowsAsync<DemoException>(() => Service(store, clock: clock).UploadMigrationEvidenceAsync(Owner, input, Token))).StatusCode);
        Assert.Empty((await service.GetMigrationEvidenceAsync(Owner, draft.Id, token: Token)).Sections);
        clock.Now += TimeSpan.FromMinutes(16);
        Assert.True((await service.UploadMigrationEvidenceAsync(Owner, input with { Password = Password }, Token)).CanConfirm);
    }
}
