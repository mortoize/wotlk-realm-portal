using System.Data;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RealmPortal.Native.Addons;

namespace RealmPortal.Native.Persistence;

public sealed class PortalAddonCatalogRow
{
    public int Id { get; set; } = 1;
    public string DocumentJson { get; set; } = "{}";
    public long Revision { get; set; }
}

/// <summary>Small, bounded source/catalog aggregate; no binaries, tokens or game data.</summary>
public sealed class MySqlAddonCatalogStore(Func<PortalDataOptions> options, string auditRealm) : IAddonCatalogStore
{
    private PortalDbContext Context()
    {
        var current = options();
        return new(new DbContextOptionsBuilder<PortalDbContext>().UseMySql(current.ConnectionString, new MySqlServerVersion(Version.Parse(current.ServerVersion))).Options);
    }
    public async Task<AddonCatalogState> ReadAsync(CancellationToken token)
    {
        await using var db = Context();
        var row = await db.AddonCatalog.AsNoTracking().SingleOrDefaultAsync(x => x.Id == 1, token);
        return row is null ? new() : JsonSerializer.Deserialize<AddonCatalogState>(row.DocumentJson) ?? throw new InvalidDataException("Invalid addon catalog.");
    }
    public async Task<T> UpdateAsync<T>(Func<AddonCatalogState, T> change, CancellationToken token, AddonAudit? audit = null)
    {
        await using var db = Context();
        // The existing portal root serializes first-row creation with all other own-DB writers.
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
        _ = await db.Configurations.FromSqlRaw("SELECT * FROM portal_configuration WHERE Id=1 FOR UPDATE").ToListAsync(token);
        var row = await db.AddonCatalog.SingleOrDefaultAsync(x => x.Id == 1, token);
        if (row is null) { row = new(); db.AddonCatalog.Add(row); }
        var state = JsonSerializer.Deserialize<AddonCatalogState>(row.DocumentJson) ?? throw new InvalidDataException("Invalid addon catalog.");
        var result = change(state);
        if (state.Sources.Count > AddonCatalogOptions.MaximumSources) throw new InvalidDataException("Addon catalog exceeds its source limit.");
        var document = JsonSerializer.Serialize(state);
        if (row.DocumentJson == document) { await tx.CommitAsync(token); return result; }
        row.DocumentJson = document; row.Revision++;
        if (audit is not null)
        {
            var id = Guid.NewGuid().ToString("N"); var now = DateTimeOffset.UtcNow.UtcTicks;
            db.Audit.Add(new() { RealmId = auditRealm, Actor = audit.Actor.Name, Action = audit.Action, Result = "Az addonkatalógus frissítve.", AtTicks = now });
            db.Receipts.Add(new() { Id = "addons:" + id, ActorId = audit.Actor.AccountId, RequestId = "addons-" + id, Hash = id, RealmId = auditRealm, Action = audit.Action, Status = "completed", Message = "Az addonkatalógus frissítve.", AtTicks = now });
        }
        await db.SaveChangesAsync(token); await tx.CommitAsync(token); return result;
    }
}
