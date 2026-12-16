using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using RealmPortal.Contracts;
namespace RealmPortal.Native.Persistence;

/// <summary>EF Core owns only the separate portal database. Each operation has its own context.</summary>
public sealed partial class MySqlPortalDocumentStore(NativeOptions native, PortalDataOptions options) : IPortalDocumentStore
{
    private readonly SemaphoreSlim initialization = new(1, 1);
    private bool initialized;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private PortalDbContext Context() => new(new DbContextOptionsBuilder<PortalDbContext>()
        .UseMySql(options.ConnectionString, new MySqlServerVersion(Version.Parse(options.ServerVersion))).Options);

    public async Task InitializeAsync(CancellationToken token = default)
    {
        if (initialized) return;
        await initialization.WaitAsync(token);
        try
        {
            if (initialized) return;
            options.Validate(native);
            await using var db = Context();
            if (options.ApplyMigrations) await db.Database.MigrateAsync(token);
            else if ((await db.Database.GetPendingMigrationsAsync(token)).Any())
                throw new InvalidOperationException("Portal schema migration is required. Run --migrate-portal or explicitly enable PortalData:ApplyMigrations.");
            if (!await db.Configurations.AnyAsync(token))
            {
                var document = NativePortalState.Defaults(native);
                string? legacyHash = null;
                if (!string.IsNullOrEmpty(options.LegacyJsonPath))
                {
                    var bytes = await File.ReadAllBytesAsync(options.LegacyJsonPath, token);
                    document = JsonSerializer.Deserialize<NativePortalDocument>(bytes, Json) ?? throw new InvalidDataException("Invalid legacy portal state.");
                    if (document.SchemaVersion != 1) throw new InvalidDataException("Unsupported legacy portal state schema.");
                    legacyHash = Convert.ToHexString(SHA256.HashData(bytes));
                }
                await using var transaction = await db.Database.BeginTransactionAsync(token);
                db.Configurations.Add(new() { Id = 1, LegacyImportSha256 = legacyHash });
                await Apply(db, document, [], new(ReferenceEqualityComparer.Instance), token);
                try { await db.SaveChangesAsync(token); await transaction.CommitAsync(token); }
                catch (DbUpdateException e) when (e.InnerException is MySqlException { Number: 1062 })
                {
                    await transaction.RollbackAsync(token); db.ChangeTracker.Clear();
                    if (!await db.Configurations.AnyAsync(token)) throw;
                }
            }
            initialized = true;
        }
        finally { initialization.Release(); }
    }

    public async Task<NativePortalDocument> ReadAsync(bool configurationOnly = false, CancellationToken token = default)
    {
        await InitializeAsync(token);
        await using var db = Context();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, token);
        var root = await db.Configurations.AsNoTracking().SingleAsync(token);
        var document = await Load(db, root, configurationOnly, token);
        await transaction.CommitAsync(token);
        return document;
    }

    public async Task UpdateAsync(Action<NativePortalDocument> change, CancellationToken token = default)
    {
        await InitializeAsync(token);
        await using var db = Context();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
        // All writers serialize on the same row, including other Functions processes.
        var root = (await db.Configurations.FromSqlRaw("SELECT * FROM portal_configuration WHERE Id = 1 FOR UPDATE").ToListAsync(token)).Single();
        var document = await Load(db, root, false, token);
        var originalAudit = document.Audit.Zip(await db.Audit.OrderBy(x => x.Id).ToListAsync(token))
            .ToDictionary(x => x.First, x => x.Second, (IEqualityComparer<NativeAudit>)ReferenceEqualityComparer.Instance);
        change(document);
        root.Version++;
        await Apply(db, document, originalAudit.Values.ToArray(), originalAudit, token);
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
    }

    private static async Task<NativePortalDocument> Load(PortalDbContext db, PortalConfigurationRow root, bool configurationOnly, CancellationToken token)
    {
        var realms = await db.Realms.AsNoTracking().OrderBy(x => x.Ordinal).ThenBy(x => x.Id).Select(x => new RealmSettings(x.Id, x.Name, x.Host, x.Port, x.Enabled, x.Username, false)).ToArrayAsync(token);
        var prices = await db.Prices.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.Amount, token);
        var services = await db.Services.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.Enabled, token);
        var secrets = await db.Secrets.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.Ciphertext, token);
        var providers = (await db.Providers.AsNoTracking().OrderBy(x => x.Ordinal).ThenBy(x => x.Id).ToArrayAsync(token))
            .Select(x => new ProviderInfo(x.Id, x.Name, x.Enabled, x.Status, x.Environment, x.ClientId, secrets.ContainsKey("provider:" + x.Id),x.WebhookId,secrets.ContainsKey("webhook:"+x.Id))).ToArray();
        var document = new NativePortalDocument
        {
            Settings = new(realms, prices, services, providers, root.AutomaticRewards, root.ClaimExpiry, root.TradeFee, root.ListingHours, root.Theme, root.ThemeManifest, root.Revision, root.Title, root.RegistrationEnabled, root.Policies,new(root.PaymentCurrency,(await db.Packages.AsNoTracking().OrderBy(x=>x.Ordinal).ToArrayAsync(token)).Select(x=>new ShardPackage(x.Id,x.Name,x.Shards,x.Amount,x.Enabled)).ToArray()),root.WelcomeJson is null?null:JsonSerializer.Deserialize<WelcomeSettings>(root.WelcomeJson,Json),root.ProfessionJson is null?null:JsonSerializer.Deserialize<ProfessionPolicy>(root.ProfessionJson,Json)),
            Secrets = secrets
        };
        if (!configurationOnly)
        {
            document.Receipts = (await db.Receipts.AsNoTracking().ToArrayAsync(token)).ToDictionary(x => x.Id,
                x => new NativeReceipt(x.ActorId, x.RequestId, x.Hash, x.RealmId, x.CharacterId, x.Action, x.Reason, x.Status, x.Message, new DateTimeOffset(x.AtTicks, TimeSpan.Zero), x.NativeJobId,x.ContextJson));
            document.Audit = (await db.Audit.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(token))
                .Select(x => new NativeAudit(x.RealmId, new(x.Actor, x.Action, x.Reason, x.Result, new DateTimeOffset(x.AtTicks, TimeSpan.Zero)))).ToList();
        }
        return document;
    }

    private static async Task Apply(PortalDbContext db, NativePortalDocument document, PortalAuditRow[] oldAudit, Dictionary<NativeAudit, PortalAuditRow> auditMap, CancellationToken token)
    {
        var root = db.Configurations.Local.Single(); var s = document.Settings;
        root.Revision = s.Revision; root.Title = s.PortalTitle; root.RegistrationEnabled = s.RegistrationEnabled;
        root.AutomaticRewards = s.AutomaticRewards; root.ClaimExpiry = s.ClaimExpiry; root.TradeFee = s.TradeFee;
        root.ListingHours = s.ListingHours; root.Theme = s.Theme; root.ThemeManifest = s.ThemeManifest; root.Policies = s.Policies ?? new(); root.PaymentCurrency=s.Payments?.Currency??"EUR";
        root.WelcomeJson=s.Welcome is null?null:JsonSerializer.Serialize(s.Welcome,Json);
        root.ProfessionJson=s.Professions is null?null:JsonSerializer.Serialize(s.Professions,Json);
        var packages=s.Payments?.Packages??[];
        await Sync(db.Packages,packages.ToDictionary(x=>x.Id),x=>x.Id,(x,v)=>{x.Ordinal=Array.FindIndex(packages,p=>p.Id==v.Id);x.Name=v.Name;x.Shards=v.Shards;x.Amount=v.Amount;x.Enabled=v.Enabled;},token);
        await Sync(db.Realms, s.Realms.ToDictionary(x => x.Id), x => x.Id,
            (x, v) => { x.Id = v.Id; x.Ordinal = Array.FindIndex(s.Realms, r => r.Id == v.Id); x.Name = v.Name; x.Host = v.SoapHost; x.Port = v.SoapPort; x.Enabled = v.Enabled; x.Username = v.Username; }, token);
        await Sync(db.Prices, s.Prices, x => x.Id, (x, v) => x.Amount = v, token);
        await Sync(db.Services, s.Services, x => x.Id, (x, v) => x.Enabled = v, token);
        await Sync(db.Providers, s.Providers.ToDictionary(x => x.Id), x => x.Id,
            (x, v) => { x.Id = v.Id; x.Ordinal = Array.FindIndex(s.Providers, p => p.Id == v.Id); x.Name = v.Name; x.Enabled = v.Enabled; x.Status = v.Status; x.Environment = v.Environment; x.ClientId = v.ClientId; x.WebhookId=v.WebhookId; }, token);
        await Sync(db.Secrets, document.Secrets, x => x.Id, (x, v) => x.Ciphertext = v, token);
        await Sync(db.Receipts, document.Receipts, x => x.Id,
            (x, v) => { x.ActorId = v.ActorId; x.RequestId = v.RequestId; x.Hash = v.Hash; x.RealmId = v.RealmId; x.CharacterId = v.CharacterId; x.Action = v.Action; x.Reason = v.Reason; x.Status = v.Status; x.Message = v.Message; x.AtTicks = v.At.UtcTicks; x.NativeJobId = v.NativeJobId;x.ContextJson=v.Context; }, token);
        var retained = document.Audit.Where(auditMap.ContainsKey).Select(item => auditMap[item]).ToHashSet();
        db.Audit.RemoveRange(oldAudit.Where(row => !retained.Contains(row)));
        foreach (var item in document.Audit.Where(item => !auditMap.ContainsKey(item)))
            db.Audit.Add(new() { RealmId = item.RealmId, Actor = item.Line.Actor, Action = item.Line.Action, Reason = item.Line.Reason, Result = item.Line.Result, AtTicks = item.Line.At.UtcTicks });
    }

    private static async Task Sync<TEntity, TValue>(DbSet<TEntity> set, IReadOnlyDictionary<string, TValue> values, Func<TEntity, string> key, Action<TEntity, TValue> update, CancellationToken token) where TEntity : class, IPortalKeyedRow, new()
    {
        var existing = (await set.ToListAsync(token)).ToDictionary(key);
        foreach (var pair in values)
        {
            if (!existing.TryGetValue(pair.Key, out var entity))
            {
                entity = new();
                entity.Id = pair.Key;
                set.Add(entity);
            }
            update(entity, pair.Value);
        }
        set.RemoveRange(existing.Where(pair => !values.ContainsKey(pair.Key)).Select(pair => pair.Value));
    }
}
