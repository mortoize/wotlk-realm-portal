using System.Text.Json;
using RealmPortal.Contracts;

namespace RealmPortal.Native.Lifecycle;

/// <summary>Explicit Dummy-only state. Never selected by a native account.</summary>
public sealed partial class MemoryLifecycleStore : ILifecycleStore, IMigrationEvidenceStore
{
    private readonly object gate = new();
    private readonly Dictionary<string, LifecyclePolicy> policies = [];
    private readonly Dictionary<string, (LifecyclePolicyUpdate Request, LifecyclePolicy Result)> policyRequests = [];
    private readonly List<MigrationRequestRow> requests = [];
    private static T Copy<T>(T value) => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value))!;
    public Task<LifecyclePolicy> Policy(string realm, CancellationToken token) { token.ThrowIfCancellationRequested(); lock (gate) return Task.FromResult(Copy(policies.GetValueOrDefault(realm) ?? new(realm))); }
    public Task<LifecyclePolicy> SavePolicy(PortalActor actor, LifecyclePolicyUpdate request, CancellationToken token)
    {
        token.ThrowIfCancellationRequested(); lock (gate) {
            var key = LifecycleRules.Actor(actor) + ":" + request.RequestId;
            if (policyRequests.TryGetValue(key, out var old)) { if (JsonSerializer.Serialize(old.Request) != JsonSerializer.Serialize(request)) throw new DemoException("A kérés azonosítója már más adatokhoz tartozik.", 409); return Task.FromResult(Copy(old.Result)); }
            if ((policies.GetValueOrDefault(request.Policy.Realm)?.Revision ?? 0) != request.Policy.Revision) throw new DemoException("A beállítás megváltozott. Frissítsd az oldalt.", 409);
            var result = request.Policy with { Revision = request.Policy.Revision + 1 }; policies[result.Realm] = Copy(result); policyRequests[key] = (Copy(request), Copy(result)); return Task.FromResult(Copy(result));
        }
    }
    public Task<MigrationRequestRow?> Find(string actor, string request, CancellationToken token) { token.ThrowIfCancellationRequested(); lock (gate) return Task.FromResult(Copy(requests.FirstOrDefault(x => x.ActorKey == actor && x.RequestId == request))); }
    public Task<MigrationRequestRow?> FindById(string actor, string id, CancellationToken token) { token.ThrowIfCancellationRequested(); lock (gate) return Task.FromResult(Copy(requests.FirstOrDefault(x => x.ActorKey == actor && x.Id == id))); }
    public Task<MigrationRequestRow> Add(PortalActor actor, MigrationRequestRow row, CancellationToken token)
    {
        token.ThrowIfCancellationRequested(); lock (gate) {
            var old = requests.FirstOrDefault(x => x.ActorKey == row.ActorKey && x.RequestId == row.RequestId);
            if (old is not null) { LifecycleRules.SameDraft(old, row.Realm, row.SourceRealm, row.SourceName); return Task.FromResult(Copy(old)); }
            var p = policies.GetValueOrDefault(row.Realm) ?? new(row.Realm);
            if (!p.MigrationEnabled || !LifecycleRules.Allowed(p).Contains(row.SourceRealm)) throw new DemoException("A migrálás most nem engedélyezett.", 409);
            if (requests.Count(x => x.ActorKey == row.ActorKey && x.Realm == row.Realm && x.Status != "cancelled") >= p.AccountLimit) throw new DemoException("Elérted a migrálási kérelmek korlátját.", 409);
            requests.Add(Copy(row)); return Task.FromResult(Copy(row));
        }
    }
    public Task<(MigrationRequestRow[] Rows, int Total)> Browse(string? actor, MigrationQuery query, CancellationToken token)
    {
        token.ThrowIfCancellationRequested(); lock (gate) {
            var rows = requests.Where(x => x.Realm == query.Realm && (actor is null || x.ActorKey == actor) && (query.Status == "all" || (query.Status == "active" ? x.Status != "cancelled" : x.Status == query.Status)) && (x.SourceName.Contains(query.Search, StringComparison.OrdinalIgnoreCase) || x.AccountId == query.Search)).OrderByDescending(x => x.CreatedTicks).ThenBy(x => x.Id).ToArray();
            var page = Math.Min(query.Page, Math.Max(1, (rows.Length + 24) / 25)); return Task.FromResult((Copy(rows.Skip((page - 1) * 25).Take(25).ToArray()), rows.Length));
        }
    }
    public Task<MigrationRequestRow> Cancel(PortalActor actor, string id, CancellationToken token)
    {
        token.ThrowIfCancellationRequested(); lock (gate) {
            var row = requests.FirstOrDefault(x => x.Id == id && x.ActorKey == LifecycleRules.Actor(actor)) ?? throw new DemoException("A kérelem nem található.", 404);
            if (row.Status == "cancelled") return Task.FromResult(Copy(row));
            if (row.Status is not ("verification-pending" or "preview" or "review-pending" or "approved" or "rejected")) throw new DemoException("Ez a kérelem nem vonható vissza.", 409);
            if (claims.Any(x => x.RequestId == id && x.Status != "reserved")) throw new DemoException("Ez a kérelem nem vonható vissza.", 409);
            claims.RemoveAll(x => x.RequestId == id && x.Status == "reserved");
            row.Status = "cancelled"; row.Revision++; row.UpdatedTicks = DateTimeOffset.UtcNow.UtcTicks; return Task.FromResult(Copy(row));
        }
    }
    public Task SavePreview(PortalActor actor, RestorePreview preview, CancellationToken token) { token.ThrowIfCancellationRequested(); return Task.CompletedTask; }
}
