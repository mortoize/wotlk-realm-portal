using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RealmPortal.Contracts;
using RealmPortal.Native.Persistence;

namespace RealmPortal.Native.Lifecycle;

public sealed class LifecyclePolicyRow
{
    public string Realm { get; set; } = "";
    public int Revision { get; set; }
    public string Document { get; set; } = "{}";
}
public sealed class MigrationRequestRow
{
    public string Id { get; set; } = "";
    public string ActorKey { get; set; } = "";
    public string AccountId { get; set; } = "";
    public string Realm { get; set; } = "";
    public string RequestId { get; set; } = "";
    public string SourceRealm { get; set; } = "";
    public string SourceName { get; set; } = "";
    public string Status { get; set; } = "verification-pending";
    public string Snapshot { get; set; } = "{}";
    public long CreatedTicks { get; set; }
    public long UpdatedTicks { get; set; }
    public int Revision { get; set; }
}
public sealed class RestorePreviewRow
{
    public string Id { get; set; } = "";
    public string ActorKey { get; set; } = "";
    public string Realm { get; set; } = "";
    public string CharacterGuid { get; set; } = "";
    public string Document { get; set; } = "{}";
    public long ExpiresTicks { get; set; }
}
public static class LifecycleModel
{
    public static void Configure(ModelBuilder model)
    {
        model.Entity<LifecyclePolicyRow>(b => { b.ToTable("portal_lifecycle_policies"); b.HasKey(x => x.Realm); b.Property(x => x.Realm).HasMaxLength(32); b.Property(x => x.Document).HasColumnType("longtext"); b.Property(x => x.Revision).IsConcurrencyToken(); });
        model.Entity<MigrationRequestRow>(b => {
            b.ToTable("portal_migration_requests"); b.HasKey(x => x.Id); b.Property(x => x.Id).HasMaxLength(32);
            b.Property(x => x.ActorKey).HasMaxLength(128); b.Property(x => x.AccountId).HasMaxLength(32); b.Property(x => x.Realm).HasMaxLength(32);
            b.Property(x => x.RequestId).HasMaxLength(64); b.Property(x => x.SourceRealm).HasMaxLength(32); b.Property(x => x.SourceName).HasMaxLength(12);
            b.Property(x => x.Status).HasMaxLength(32); b.Property(x => x.Snapshot).HasColumnType("longtext"); b.Property(x => x.Revision).IsConcurrencyToken();
            b.HasIndex(x => new { x.ActorKey, x.RequestId }).IsUnique(); b.HasIndex(x => new { x.Realm, x.ActorKey, x.CreatedTicks });
            b.HasIndex(x => new { x.Realm, x.Status, x.CreatedTicks });
        });
        model.Entity<RestorePreviewRow>(b => { b.ToTable("portal_restore_previews"); b.HasKey(x => x.Id); b.Property(x => x.Id).HasMaxLength(32); b.Property(x => x.ActorKey).HasMaxLength(128); b.Property(x => x.Realm).HasMaxLength(32); b.Property(x => x.CharacterGuid).HasMaxLength(32); b.Property(x => x.Document).HasColumnType("longtext"); b.HasIndex(x => x.ExpiresTicks); });
    }
}
public interface ILifecycleStore
{
    Task<LifecyclePolicy> Policy(string realm, CancellationToken token);
    Task<LifecyclePolicy> SavePolicy(PortalActor actor, LifecyclePolicyUpdate request, CancellationToken token);
    Task<MigrationRequestRow?> Find(string actor, string request, CancellationToken token);
    Task<MigrationRequestRow?> FindById(string actor, string id, CancellationToken token);
    Task<MigrationRequestRow> Add(PortalActor actor, MigrationRequestRow row, CancellationToken token);
    Task<(MigrationRequestRow[] Rows, int Total)> Browse(string? actor, MigrationQuery query, CancellationToken token);
    Task<MigrationRequestRow> Cancel(PortalActor actor, string id, CancellationToken token);
    Task SavePreview(PortalActor actor, RestorePreview preview, CancellationToken token);
}
public sealed partial class MySqlLifecycleStore(Func<PortalDataOptions> options) : ILifecycleStore, IMigrationEvidenceStore
{
    private PortalDbContext Context() { var o = options(); return new(new DbContextOptionsBuilder<PortalDbContext>().UseMySql(o.ConnectionString, new MySqlServerVersion(Version.Parse(o.ServerVersion))).Options); }
    public async Task<LifecyclePolicy> Policy(string realm, CancellationToken token)
    { await using var db = Context(); var row = await db.LifecyclePolicies.AsNoTracking().SingleOrDefaultAsync(x => x.Realm == realm, token); return row is null ? new(realm) : JsonSerializer.Deserialize<LifecyclePolicy>(row.Document)!; }
    private async Task<T> Write<T>(Func<PortalDbContext, Task<T>> change, CancellationToken token)
    {
        await using var db = Context(); await using var tx = await db.Database.BeginTransactionAsync(token);
        _ = await db.Configurations.FromSqlRaw("SELECT * FROM portal_configuration WHERE Id=1 FOR UPDATE").ToListAsync(token);
        var result = await change(db); await db.SaveChangesAsync(token); await tx.CommitAsync(token); return result;
    }
    public Task<LifecyclePolicy> SavePolicy(PortalActor actor, LifecyclePolicyUpdate request, CancellationToken token) => Write(async db => {
        var replay = await db.Receipts.SingleOrDefaultAsync(x => x.ActorId == actor.AccountId && x.RequestId == "lcp:" + request.RequestId, token);
        var payload = JsonSerializer.Serialize(request.Policy);
        if (replay is not null) {
            var saved = JsonSerializer.Deserialize<PolicyReceipt>(replay.ContextJson!)!;
            if (saved.Actor != LifecycleRules.Actor(actor) || saved.Payload != payload) throw new DemoException("A kérés azonosítója már más adatokhoz tartozik.", 409);
            return saved.Result;
        }
        var row = await db.LifecyclePolicies.SingleOrDefaultAsync(x => x.Realm == request.Policy.Realm, token);
        if ((row?.Revision ?? 0) != request.Policy.Revision) throw new DemoException("A beállítás megváltozott. Frissítsd az oldalt.", 409);
        var result = request.Policy with { Revision = request.Policy.Revision + 1 };
        if (row is null) { row = new() { Realm = result.Realm }; db.LifecyclePolicies.Add(row); }
        row.Revision = result.Revision; row.Document = JsonSerializer.Serialize(result);
        Audit(db, actor, result.Realm, "migration-policy", "completed", "A migrálási szabályok elmentve.", "lcp:" + request.RequestId, JsonSerializer.Serialize(new PolicyReceipt(LifecycleRules.Actor(actor), payload, result)));
        return result;
    }, token);
    private sealed record PolicyReceipt(string Actor, string Payload, LifecyclePolicy Result);
    public async Task<MigrationRequestRow?> Find(string actor, string request, CancellationToken token)
    { await using var db = Context(); return await db.MigrationRequests.AsNoTracking().SingleOrDefaultAsync(x => x.ActorKey == actor && x.RequestId == request, token); }
    public async Task<MigrationRequestRow?> FindById(string actor, string id, CancellationToken token)
    { await using var db = Context(); return await db.MigrationRequests.AsNoTracking().SingleOrDefaultAsync(x => x.ActorKey == actor && x.Id == id, token); }
    public Task<MigrationRequestRow> Add(PortalActor actor, MigrationRequestRow row, CancellationToken token) => Write(async db => {
        var old = await db.MigrationRequests.SingleOrDefaultAsync(x => x.ActorKey == row.ActorKey && x.RequestId == row.RequestId, token);
        if (old is not null) { LifecycleRules.SameDraft(old, row.Realm, row.SourceRealm, row.SourceName); return old; }
        var policy = await db.LifecyclePolicies.SingleOrDefaultAsync(x => x.Realm == row.Realm, token);
        var current = policy is null ? new LifecyclePolicy(row.Realm) : JsonSerializer.Deserialize<LifecyclePolicy>(policy.Document)!;
        if (!current.MigrationEnabled || !LifecycleRules.Allowed(current).Contains(row.SourceRealm)) throw new DemoException("A migrálás most nem engedélyezett.", 409);
        if (await db.MigrationRequests.CountAsync(x => x.ActorKey == row.ActorKey && x.Realm == row.Realm && x.Status != "cancelled", token) >= current.AccountLimit) throw new DemoException("Elérted a migrálási kérelmek korlátját.", 409);
        db.MigrationRequests.Add(row);
        Audit(db, actor, row.Realm, "migration-discovery", "pending", row.SourceName + " · " + row.SourceRealm, "lcm:" + row.RequestId, JsonSerializer.Serialize(new { row.Id, row.SourceRealm, row.SourceName }));
        return row;
    }, token);
    public async Task<(MigrationRequestRow[] Rows, int Total)> Browse(string? actor, MigrationQuery query, CancellationToken token)
    {
        await using var db = Context(); var rows = db.MigrationRequests.AsNoTracking().Where(x => x.Realm == query.Realm);
        if (actor is not null) rows = rows.Where(x => x.ActorKey == actor);
        if (query.Status == "active") rows = rows.Where(x => x.Status != "cancelled");
        else if (query.Status != "all") rows = rows.Where(x => x.Status == query.Status);
        if (query.Search.Length > 0) { var term = query.Search.ToLowerInvariant(); rows = rows.Where(x => x.SourceName.ToLower().Contains(term) || x.AccountId == term); }
        var count = await rows.CountAsync(token); var page = Math.Min(query.Page, Math.Max(1, (count + 24) / 25));
        return (await rows.OrderByDescending(x => x.CreatedTicks).ThenBy(x => x.Id).Skip((page - 1) * 25).Take(25).ToArrayAsync(token), count);
    }
    public Task<MigrationRequestRow> Cancel(PortalActor actor, string id, CancellationToken token) => Write(async db => {
        var key = LifecycleRules.Actor(actor); var row = await db.MigrationRequests.SingleOrDefaultAsync(x => x.Id == id && x.ActorKey == key, token) ?? throw new DemoException("A kérelem nem található.", 404);
        if (row.Status == "cancelled") return row;
        if (row.Status is not ("verification-pending" or "preview" or "review-pending" or "approved" or "rejected")) throw new DemoException("Ez a kérelem nem vonható vissza.", 409);
        if (await db.MigrationClaims.AnyAsync(x => x.RequestId == id && x.Status != "reserved", token)) throw new DemoException("Ez a kérelem nem vonható vissza.", 409);
        db.MigrationClaims.RemoveRange(await db.MigrationClaims.Where(x => x.RequestId == id && x.Status == "reserved").ToArrayAsync(token));
        row.Status = "cancelled"; row.Revision++; row.UpdatedTicks = DateTimeOffset.UtcNow.UtcTicks;
        Audit(db, actor, row.Realm, "migration-cancel", "cancelled", row.SourceName + " · " + row.SourceRealm, "lcc:" + id, JsonSerializer.Serialize(new { row.Id })); return row;
    }, token);
    public Task SavePreview(PortalActor actor, RestorePreview preview, CancellationToken token) => Write(async db => {
        var now = DateTimeOffset.UtcNow.UtcTicks;
        await db.RestorePreviews.Where(x => x.ExpiresTicks < now).ExecuteDeleteAsync(token);
        var key = LifecycleRules.Actor(actor);
        if (await db.RestorePreviews.CountAsync(x => x.ActorKey == key, token) >= 20) throw new DemoException("Túl sok előnézet. Próbáld újra később.", 429);
        db.RestorePreviews.Add(new() { Id = preview.Id, ActorKey = key, Realm = preview.Character.Realm, CharacterGuid = preview.Character.Guid, Document = JsonSerializer.Serialize(preview), ExpiresTicks = preview.ExpiresAt.UtcTicks });
        return true;
    }, token);
    private static void Audit(PortalDbContext db, PortalActor actor, string realm, string action, string status, string message, string request, string context)
    {
        db.Receipts.Add(new() { Id = Guid.NewGuid().ToString("N"), ActorId = actor.AccountId, RequestId = request, RealmId = realm, Action = action, Status = status, Message = message, AtTicks = DateTimeOffset.UtcNow.UtcTicks, ContextJson = context });
        db.Audit.Add(new() { RealmId = realm, Actor = actor.Name, Action = action, Result = message, AtTicks = DateTimeOffset.UtcNow.UtcTicks });
    }
}
