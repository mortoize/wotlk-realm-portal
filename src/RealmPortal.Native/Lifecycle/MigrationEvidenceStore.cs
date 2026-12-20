using Microsoft.EntityFrameworkCore;
using RealmPortal.Contracts;
using RealmPortal.Native.Persistence;

namespace RealmPortal.Native.Lifecycle;

public sealed class MigrationEvidenceRow
{
    public string RequestId { get; set; } = "";
    public int Revision { get; set; }
    public string Ciphertext { get; set; } = "";
    public int UnlockAttempts { get; set; }
    public long UnlockWindowTicks { get; set; }
}
public sealed class MigrationClaimRow
{
    public string SourceKey { get; set; } = "";
    public string RequestId { get; set; } = "";
    public string Status { get; set; } = "reserved";
    public string PlanDigest { get; set; } = "";
    public long AtTicks { get; set; }
}
public static class MigrationEvidenceModel
{
    public static void Configure(ModelBuilder model)
    {
        model.Entity<MigrationEvidenceRow>(b => {
            b.ToTable("portal_migration_evidence"); b.HasKey(x => x.RequestId); b.Property(x => x.RequestId).HasMaxLength(32);
            b.Property(x => x.Ciphertext).HasColumnType("longtext"); b.Property(x => x.Revision).IsConcurrencyToken();
            b.HasOne<MigrationRequestRow>().WithOne().HasForeignKey<MigrationEvidenceRow>(x => x.RequestId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<MigrationClaimRow>(b => {
            b.ToTable("portal_migration_claims"); b.HasKey(x => x.SourceKey); b.Property(x => x.SourceKey).HasMaxLength(128);
            b.Property(x => x.RequestId).HasMaxLength(32); b.Property(x => x.Status).HasMaxLength(16); b.Property(x => x.PlanDigest).HasMaxLength(64);
            b.HasIndex(x => x.RequestId).IsUnique();
            b.HasOne<MigrationRequestRow>().WithMany().HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
public sealed record MigrationEvidenceBundle(MigrationRequestRow Request, MigrationEvidenceRow? Evidence, LifecyclePolicy Policy);
public sealed class MigrationEvidenceChange(MigrationRequestRow request, MigrationEvidenceRow evidence, LifecyclePolicy policy, List<MigrationClaimRow> claims)
{
    public MigrationRequestRow Request => request;
    public MigrationEvidenceRow Evidence => evidence;
    public LifecyclePolicy Policy => policy;
    public List<MigrationClaimRow> Claims => claims;
    public string AuditAction { get; set; } = "";
    public string ActorId { get; set; } = "";
    public string ActorName { get; set; } = "";
    public string AuditReason { get; set; } = "";
}
public interface IMigrationEvidenceStore
{
    Task<MigrationEvidenceBundle?> ReadEvidence(string id, CancellationToken token);
    Task<T> EditEvidence<T>(string id, string? sourceKey, Func<MigrationEvidenceChange, T> edit, CancellationToken token);
}
public sealed partial class MySqlLifecycleStore
{
    public async Task<MigrationEvidenceBundle?> ReadEvidence(string id, CancellationToken token)
    {
        await using var db = Context(); var row = await db.MigrationRequests.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, token);
        if (row is null) return null;
        return new(row, await db.MigrationEvidence.AsNoTracking().SingleOrDefaultAsync(x => x.RequestId == id, token), await Policy(row.Realm, token));
    }
    public Task<T> EditEvidence<T>(string id, string? sourceKey, Func<MigrationEvidenceChange, T> edit, CancellationToken token) => Write(async db => {
        var row = await db.MigrationRequests.SingleOrDefaultAsync(x => x.Id == id, token) ?? throw new DemoException("A kérelem nem található.", 404);
        var evidence = await db.MigrationEvidence.SingleOrDefaultAsync(x => x.RequestId == id, token);
        if (evidence is null) { evidence = new() { RequestId = id }; db.MigrationEvidence.Add(evidence); }
        var policyRow = await db.LifecyclePolicies.SingleOrDefaultAsync(x => x.Realm == row.Realm, token);
        var policy = policyRow is null ? new LifecyclePolicy(row.Realm) : System.Text.Json.JsonSerializer.Deserialize<LifecyclePolicy>(policyRow.Document)!;
        var claimRows = await db.MigrationClaims.Where(x => x.RequestId == id || x.SourceKey == sourceKey).ToListAsync(token);
        var active = claimRows.ToList(); var change = new MigrationEvidenceChange(row, evidence, policy, active); var result = edit(change);
        db.MigrationClaims.RemoveRange(claimRows.Except(active)); db.MigrationClaims.AddRange(active.Except(claimRows));
        if (change.AuditAction.Length > 0) {
            var now = DateTimeOffset.UtcNow.UtcTicks;
            db.Receipts.Add(new() { Id = Guid.NewGuid().ToString("N"), ActorId = change.ActorId, RequestId = "mge:" + Guid.NewGuid().ToString("N"), RealmId = row.Realm, Action = change.AuditAction, Status = row.Status, Reason = change.AuditReason, Message = row.SourceName + " · " + row.SourceRealm, AtTicks = now, ContextJson = System.Text.Json.JsonSerializer.Serialize(new { row.Id, OwnerAccountId = row.AccountId, evidence.Revision }) });
            db.Audit.Add(new() { RealmId = row.Realm, Actor = change.ActorName, Action = change.AuditAction, Reason = change.AuditReason, Result = row.SourceName + " · " + row.SourceRealm, AtTicks = now });
        }
        return result;
    }, token);
}
public sealed partial class MemoryLifecycleStore
{
    private readonly Dictionary<string, MigrationEvidenceRow> evidenceRows = [];
    private readonly List<MigrationClaimRow> claims = [];
    public Task<MigrationEvidenceBundle?> ReadEvidence(string id, CancellationToken token)
    {
        token.ThrowIfCancellationRequested(); lock (gate) {
            var row = requests.SingleOrDefault(x => x.Id == id);
            return Task.FromResult(row is null ? null : new MigrationEvidenceBundle(Copy(row), Copy(evidenceRows.GetValueOrDefault(id)), Copy(policies.GetValueOrDefault(row.Realm) ?? new(row.Realm))));
        }
    }
    public Task<T> EditEvidence<T>(string id, string? sourceKey, Func<MigrationEvidenceChange, T> edit, CancellationToken token)
    {
        token.ThrowIfCancellationRequested(); lock (gate) {
            var old = requests.SingleOrDefault(x => x.Id == id) ?? throw new DemoException("A kérelem nem található.", 404);
            var row = Copy(old); var evidence = Copy(evidenceRows.GetValueOrDefault(id) ?? new() { RequestId = id });
            var relevant = claims.Where(x => x.RequestId == id || x.SourceKey == sourceKey).ToArray(); var active = Copy(relevant).ToList();
            var result = edit(new(row, evidence, Copy(policies.GetValueOrDefault(row.Realm) ?? new(row.Realm)), active));
            requests[requests.IndexOf(old)] = row; evidenceRows[id] = evidence; foreach (var claim in relevant) claims.Remove(claim); claims.AddRange(active); return Task.FromResult(result);
        }
    }
}
