using System.Text.Json;
using RealmPortal.Contracts;

namespace RealmPortal.Native.Lifecycle;

/// <summary>Portal-owned discovery and immutable previews. No unproved native mutation is dispatched.</summary>
public sealed class CharacterLifecycleService(ILifecycleStore store, IMigrationSourceReader source, IDeletedCharacterReader deleted,
    Func<PortalActor, string, bool, CancellationToken, Task> authorize, TimeProvider time, bool synthetic = false) : IPortalCharacterLifecycle
{
    public async Task<LifecycleOptions> GetLifecycleOptionsAsync(PortalActor actor, string realm, CancellationToken token = default)
    { LifecycleRules.Realm(realm); await authorize(actor, realm, false, token); return new(await store.Policy(realm, token), LifecycleRules.Readiness(synthetic), LifecycleRules.SourceRealms.ToArray()); }
    public async Task<LifecyclePolicy> SaveLifecyclePolicyAsync(PortalActor actor, LifecyclePolicyUpdate request, CancellationToken token = default)
    {
        LifecycleRules.Request(request.RequestId); LifecycleRules.Policy(request.Policy); await authorize(actor, request.Policy.Realm, true, token);
        return await store.SavePolicy(actor, request with { Policy = request.Policy with { SourceRealms = LifecycleRules.Allowed(request.Policy).ToArray() } }, token);
    }
    public async Task<MigrationRequestInfo> CreateMigrationDraftAsync(PortalActor actor, MigrationDraftRequest request, CancellationToken token = default)
    {
        LifecycleRules.Request(request.RequestId); LifecycleRules.Realm(request.Realm); LifecycleRules.Name(request.SourceName); await authorize(actor, request.Realm, false, token);
        var old = await store.Find(LifecycleRules.Actor(actor), request.RequestId, token);
        if (old is not null) { LifecycleRules.SameDraft(old, request.Realm, request.SourceRealm, request.SourceName); return Info(old, await store.Policy(request.Realm, token)); }
        var policy = await store.Policy(request.Realm, token);
        if (!policy.MigrationEnabled || !LifecycleRules.Allowed(policy).Contains(request.SourceRealm)) throw new DemoException("A migrálás most nem engedélyezett.", 409);
        var existing = await store.Browse(LifecycleRules.Actor(actor), new(request.Realm, Status: "active"), token);
        if (existing.Total >= policy.AccountLimit) throw new DemoException("Elérted a migrálási kérelmek korlátját.", 409);
        var snapshot = await source.Read(request.SourceRealm, request.SourceName, token);
        var now = time.GetUtcNow().UtcTicks;
        var row = await store.Add(actor, new() { Id = Guid.NewGuid().ToString("N"), ActorKey = LifecycleRules.Actor(actor), AccountId = actor.AccountId, Realm = request.Realm, RequestId = request.RequestId, SourceRealm = snapshot.Realm, SourceName = snapshot.Name, Snapshot = JsonSerializer.Serialize(snapshot), CreatedTicks = now, UpdatedTicks = now }, token);
        return Info(row, await store.Policy(request.Realm, token));
    }
    public async Task<MigrationRequestPage> GetMigrationRequestsAsync(PortalActor actor, MigrationQuery query, bool admin = false, CancellationToken token = default)
    {
        LifecycleRules.Realm(query.Realm); LifecycleRules.Query(query.Search, query.Page);
        if (query.Status is not ("all" or "verification-pending" or "preview" or "review-pending" or "approved" or "rejected" or "cancelled")) throw new DemoException("Érvénytelen keresés.");
        await authorize(actor, query.Realm, admin, token); var page = await store.Browse(admin ? null : LifecycleRules.Actor(actor), query, token); var policy = await store.Policy(query.Realm, token);
        return new(page.Rows.Select(x => Info(x, policy)).ToArray(), page.Total, Math.Min(query.Page, Math.Max(1, (page.Total + 24) / 25)), Math.Max(1, (page.Total + 24) / 25));
    }
    public async Task<MigrationRequestInfo> ExecuteMigrationActionAsync(PortalActor actor, MigrationAction request, CancellationToken token = default)
    {
        if (!Guid.TryParseExact(request.Id, "N", out _) || request.Action != "cancel") throw new DemoException("Ez a migrálási művelet még nem érhető el.", 409);
        var existing = await store.FindById(LifecycleRules.Actor(actor), request.Id, token) ?? throw new DemoException("A kérelem nem található.", 404);
        await authorize(actor, existing.Realm, false, token);
        var row = await store.Cancel(actor, request.Id, token); return Info(row, await store.Policy(row.Realm, token));
    }
    public async Task<DeletedCharacterPage> GetDeletedCharactersAsync(PortalActor actor, DeletedCharacterQuery query, CancellationToken token = default)
    {
        LifecycleRules.Realm(query.Realm); LifecycleRules.Query(query.Search, query.Page); LifecycleRules.Query(query.Account, query.Page);
        if (query.Sort is not ("deleted" or "name" or "level" or "account")) throw new DemoException("Érvénytelen keresés.");
        await authorize(actor, query.Realm, true, token); var result = await deleted.Read(query, token); var pages = Math.Max(1, (result.Total + 24) / 25);
        return new(result.Rows, result.Total, Math.Min(query.Page, pages), pages, LifecycleRules.Readiness(synthetic));
    }
    public async Task<RestorePreview> PreviewCharacterRestoreAsync(PortalActor actor, RestorePreviewRequest request, CancellationToken token = default)
    {
        LifecycleRules.Realm(request.Realm); if (!uint.TryParse(request.Guid, out var guid) || guid < 1) throw new DemoException("Érvénytelen karakterazonosító.");
        if (request.Name is null) throw new DemoException("Érvénytelen karakterazonosító."); if (request.Name.Length > 0) LifecycleRules.Name(request.Name);
        await authorize(actor, request.Realm, true, token); var row = await deleted.Find(request.Realm, guid.ToString(System.Globalization.CultureInfo.InvariantCulture), token) ?? throw new DemoException("A törölt karakter nem található.", 404);
        var blockers = new List<string> { "A restore natív végrehajtásának ellenőrzése szükséges." };
        if (row.OriginalAccountId == "0" || row.OriginalAccountName is null) blockers.Add("Az eredeti account nem található.");
        var preview = new RestorePreview(Guid.NewGuid().ToString("N"), row, request.Name.Length > 0 ? request.Name : row.Name, time.GetUtcNow().AddMinutes(5), blockers.ToArray());
        await store.SavePreview(actor, preview, token); return preview;
    }
    private static MigrationRequestInfo Info(MigrationRequestRow row, LifecyclePolicy policy)
    {
        var snapshot = JsonSerializer.Deserialize<MigrationSource>(row.Snapshot)!; var blockers = new List<string>();
        if (row.Status != "cancelled") {
            blockers.Add("Forráskarakter hiteles ellenőrzője szükséges."); blockers.Add("Új karakter biztonságos natív létrehozása szükséges.");
            if (!policy.MigrationEnabled) blockers.Add("A migrálás most nem engedélyezett.");
            if (!LifecycleRules.Allowed(policy).Contains(row.SourceRealm)) blockers.Add("Ez a forrásrealm nem engedélyezett.");
            if (snapshot.Level > policy.MaximumLevel) blockers.Add("A forrás szintje meghaladja a beállított korlátot.");
        }
        return new(row.Id, row.Realm, row.AccountId, row.SourceRealm, row.SourceName, row.Status, snapshot, new(row.CreatedTicks, TimeSpan.Zero), new(row.UpdatedTicks, TimeSpan.Zero), blockers.ToArray());
    }
}
