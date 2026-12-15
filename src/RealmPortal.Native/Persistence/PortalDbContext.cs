using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using RealmPortal.Contracts;
namespace RealmPortal.Native.Persistence;

public sealed class PortalDbContext(DbContextOptions<PortalDbContext> options) : DbContext(options)
{
    public DbSet<PortalConfigurationRow> Configurations => Set<PortalConfigurationRow>();
    public DbSet<PortalRealmRow> Realms => Set<PortalRealmRow>();
    public DbSet<PortalPriceRow> Prices => Set<PortalPriceRow>();
    public DbSet<PortalServiceRow> Services => Set<PortalServiceRow>();
    public DbSet<PortalProviderRow> Providers => Set<PortalProviderRow>();
    public DbSet<PortalSecretRow> Secrets => Set<PortalSecretRow>();
    public DbSet<PortalReceiptRow> Receipts => Set<PortalReceiptRow>();
    public DbSet<PortalAuditRow> Audit => Set<PortalAuditRow>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.UseCollation("utf8mb4_bin");
        model.Entity<PortalConfigurationRow>(b =>
        {
            b.ToTable("portal_configuration"); b.HasKey(x => x.Id); b.Property(x => x.Version).IsConcurrencyToken();
            b.Property(x => x.Title).HasMaxLength(100); b.Property(x => x.Theme).HasMaxLength(32);
            b.Property(x => x.ClaimExpiry).HasMaxLength(32); b.Property(x => x.TradeFee).HasMaxLength(60);
            b.Property(x => x.LegacyImportSha256).HasMaxLength(64);
            b.ComplexProperty(x => x.Policies, p => p.Property(x => x.RewardTimeZone).HasMaxLength(100));
        });
        model.Entity<PortalRealmRow>(b => { b.ToTable("portal_realms"); b.HasKey(x => x.Id); b.Property(x => x.Id).HasMaxLength(32); b.Property(x => x.Name).HasMaxLength(80); b.Property(x => x.Host).HasMaxLength(255); b.Property(x => x.Username).HasMaxLength(17); });
        model.Entity<PortalPriceRow>(b => { b.ToTable("portal_prices"); b.HasKey(x => x.Id); b.Property(x => x.Id).HasMaxLength(64); b.Property(x => x.Amount).HasMaxLength(60); });
        model.Entity<PortalServiceRow>(b => { b.ToTable("portal_services"); b.HasKey(x => x.Id); b.Property(x => x.Id).HasMaxLength(64); });
        model.Entity<PortalProviderRow>(b => { b.ToTable("portal_providers"); b.HasKey(x => x.Id); b.Property(x => x.Id).HasMaxLength(32); b.Property(x => x.Name).HasMaxLength(80); b.Property(x => x.Status).HasMaxLength(100); b.Property(x => x.Environment).HasMaxLength(16); b.Property(x => x.ClientId).HasMaxLength(256); });
        model.Entity<PortalSecretRow>(b => { b.ToTable("portal_secrets"); b.HasKey(x => x.Id); b.Property(x => x.Id).HasMaxLength(64); });
        model.Entity<PortalReceiptRow>(b =>
        {
            b.ToTable("portal_receipts"); b.HasKey(x => x.Id); b.Property(x => x.Id).HasMaxLength(160);
            b.Property(x => x.ActorId).HasMaxLength(32); b.Property(x => x.RequestId).HasMaxLength(128); b.Property(x => x.Hash).HasMaxLength(64);
            b.Property(x => x.RealmId).HasMaxLength(32); b.Property(x => x.CharacterId).HasMaxLength(32); b.Property(x => x.Action).HasMaxLength(160);
            b.Property(x => x.Status).HasMaxLength(32); b.Property(x => x.NativeJobId).HasMaxLength(128);
            b.HasIndex(x => new { x.ActorId, x.RequestId }).IsUnique(); b.HasIndex(x => new { x.RealmId, x.AtTicks });
        });
        model.Entity<PortalAuditRow>(b => { b.ToTable("portal_audit"); b.HasKey(x => x.Id); b.Property(x => x.RealmId).HasMaxLength(32); b.Property(x => x.Actor).HasMaxLength(128); b.Property(x => x.Action).HasMaxLength(160); b.HasIndex(x => new { x.RealmId, x.AtTicks }); });
    }
}

public sealed class PortalConfigurationRow
{
    public int Id { get; set; } = 1;
    public long Version { get; set; }
    public int Revision { get; set; } = 1;
    public string Title { get; set; } = "";
    public bool RegistrationEnabled { get; set; } = true;
    public bool AutomaticRewards { get; set; }
    public string ClaimExpiry { get; set; } = "server-day";
    public string TradeFee { get; set; } = "0";
    public int ListingHours { get; set; } = 48;
    public string Theme { get; set; } = "dalaran";
    public string ThemeManifest { get; set; } = "";
    public string? LegacyImportSha256 { get; set; }
    public PortalPolicies Policies { get; set; } = new();
}
public interface IPortalKeyedRow { string Id { get; set; } }
public sealed class PortalRealmRow : IPortalKeyedRow { public int Ordinal { get; set; } public string Id { get; set; } = ""; public string Name { get; set; } = ""; public string Host { get; set; } = ""; public int Port { get; set; } public bool Enabled { get; set; } public string Username { get; set; } = ""; }
public sealed class PortalPriceRow : IPortalKeyedRow { public string Id { get; set; } = ""; public string Amount { get; set; } = "0"; }
public sealed class PortalServiceRow : IPortalKeyedRow { public string Id { get; set; } = ""; public bool Enabled { get; set; } }
public sealed class PortalProviderRow : IPortalKeyedRow { public int Ordinal { get; set; } public string Id { get; set; } = ""; public string Name { get; set; } = ""; public bool Enabled { get; set; } public string Status { get; set; } = ""; public string Environment { get; set; } = "sandbox"; public string ClientId { get; set; } = ""; }
public sealed class PortalSecretRow : IPortalKeyedRow { public string Id { get; set; } = ""; public string Ciphertext { get; set; } = ""; }
public sealed class PortalReceiptRow : IPortalKeyedRow
{
    public string Id { get; set; } = ""; public string ActorId { get; set; } = ""; public string RequestId { get; set; } = ""; public string Hash { get; set; } = "";
    public string RealmId { get; set; } = ""; public string? CharacterId { get; set; } public string Action { get; set; } = ""; public string Reason { get; set; } = "";
    public string Status { get; set; } = ""; public string Message { get; set; } = ""; public long AtTicks { get; set; } public string? NativeJobId { get; set; }
}
public sealed class PortalAuditRow { public long Id { get; set; } public string RealmId { get; set; } = ""; public string Actor { get; set; } = ""; public string Action { get; set; } = ""; public string Reason { get; set; } = ""; public string Result { get; set; } = ""; public long AtTicks { get; set; } }

public sealed class PortalDesignTimeFactory : IDesignTimeDbContextFactory<PortalDbContext>
{
    public PortalDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<PortalDbContext>().UseMySql(
        Environment.GetEnvironmentVariable("PORTAL_MIGRATION_CONNECTION") ?? "Server=localhost;Database=realmportal;User=realmportal;Password=design-time-only",
        new MySqlServerVersion(new Version(8, 4, 0))).Options);
}
