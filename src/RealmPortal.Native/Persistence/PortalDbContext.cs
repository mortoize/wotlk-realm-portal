using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using RealmPortal.Contracts;
namespace RealmPortal.Native.Persistence;

public sealed class PortalDbContext(DbContextOptions<PortalDbContext> options) : DbContext(options)
{
    public DbSet<RealmPortal.Native.Movements.MovementRow> AccountMovements => Set<RealmPortal.Native.Movements.MovementRow>();
    public DbSet<RealmPortal.Native.Lifecycle.MigrationEvidenceRow> MigrationEvidence => Set<RealmPortal.Native.Lifecycle.MigrationEvidenceRow>();
    public DbSet<RealmPortal.Native.Lifecycle.MigrationClaimRow> MigrationClaims => Set<RealmPortal.Native.Lifecycle.MigrationClaimRow>();
    public DbSet<RealmPortal.Native.Lifecycle.LifecyclePolicyRow> LifecyclePolicies => Set<RealmPortal.Native.Lifecycle.LifecyclePolicyRow>();
    public DbSet<RealmPortal.Native.Lifecycle.MigrationRequestRow> MigrationRequests => Set<RealmPortal.Native.Lifecycle.MigrationRequestRow>();
    public DbSet<RealmPortal.Native.Lifecycle.RestorePreviewRow> RestorePreviews => Set<RealmPortal.Native.Lifecycle.RestorePreviewRow>();
    public DbSet<PortalAddonCatalogRow> AddonCatalog => Set<PortalAddonCatalogRow>();
    public DbSet<PortalStorePolicyRow> StorePolicies=>Set<PortalStorePolicyRow>();
    public DbSet<PortalStoreItemRow> StoreItems=>Set<PortalStoreItemRow>();
    public DbSet<AccountProfileRow> Profiles=>Set<AccountProfileRow>();
    public DbSet<PortalServiceQuoteRow> ServiceQuotes=>Set<PortalServiceQuoteRow>();
    public DbSet<PortalServiceOrderRow> ServiceOrders=>Set<PortalServiceOrderRow>();
    public DbSet<RealmPortal.Native.Security.SecurityDocumentRow> SecurityDocuments => Set<RealmPortal.Native.Security.SecurityDocumentRow>();
    public DbSet<PortalConfigurationRow> Configurations => Set<PortalConfigurationRow>();
    public DbSet<PortalRealmRow> Realms => Set<PortalRealmRow>();
    public DbSet<PortalPriceRow> Prices => Set<PortalPriceRow>();
    public DbSet<PortalServiceRow> Services => Set<PortalServiceRow>();
    public DbSet<PortalProviderRow> Providers => Set<PortalProviderRow>();
    public DbSet<PortalSecretRow> Secrets => Set<PortalSecretRow>();
    public DbSet<PortalReceiptRow> Receipts => Set<PortalReceiptRow>();
    public DbSet<PortalAuditRow> Audit => Set<PortalAuditRow>();

    public DbSet<PortalPackageRow> Packages=>Set<PortalPackageRow>();
    public DbSet<PortalPaymentRow> Payments=>Set<PortalPaymentRow>();
    public DbSet<PortalWalletRow> Wallets=>Set<PortalWalletRow>();
    public DbSet<PortalLedgerRow> Ledger=>Set<PortalLedgerRow>();
    public DbSet<PortalPaymentEventRow> PaymentEvents=>Set<PortalPaymentEventRow>();

    public DbSet<PortalStoreSetRow> StoreSets=>Set<PortalStoreSetRow>();
    public DbSet<PortalTradeListingRow> TradeListings => Set<PortalTradeListingRow>();
    public DbSet<PortalTradeEscrowRow> TradeEscrows => Set<PortalTradeEscrowRow>();
    public DbSet<PortalTradeOperationRow> TradeOperations => Set<PortalTradeOperationRow>();
    public DbSet<PortalTradePolicyRow> TradePolicies => Set<PortalTradePolicyRow>();
    protected override void OnModelCreating(ModelBuilder model)
    {
        RealmPortal.Native.Movements.MovementModel.Configure(model);
        model.UseCollation("utf8mb4_bin");
        RealmPortal.Native.Lifecycle.LifecycleModel.Configure(model);
        RealmPortal.Native.Lifecycle.MigrationEvidenceModel.Configure(model);
        model.Entity<PortalAddonCatalogRow>(b => { b.ToTable("portal_addon_catalog"); b.HasKey(x => x.Id); b.Property(x => x.DocumentJson).HasColumnType("longtext"); b.Property(x => x.Revision).IsConcurrencyToken(); });
        TradeModel.Configure(model);
        model.Entity<PortalStorePolicyRow>().Property(x=>x.SourceFingerprint).HasMaxLength(64).HasDefaultValue("");
        model.Entity<PortalStorePolicyRow>().Property(x=>x.RefreshLease).HasMaxLength(32);
        model.Entity<PortalStoreSetRow>(b=>{b.ToTable("portal_store_sets");b.HasKey(x=>new{x.RealmId,x.Id});b.Property(x=>x.RealmId).HasMaxLength(32);b.Property(x=>x.Id).HasMaxLength(32);b.Property(x=>x.Name).HasMaxLength(120);b.Property(x=>x.Revision).IsConcurrencyToken();b.HasIndex(x=>new{x.RealmId,x.Name,x.Id});});
        model.Entity<PortalStorePolicyRow>(b=>{b.ToTable("portal_store_policies");b.HasKey(x=>x.RealmId);b.Property(x=>x.RealmId).HasMaxLength(32);b.Property(x=>x.CatalogVersion).HasMaxLength(64);b.Property(x=>x.PolicyJson).HasColumnType("longtext");b.Property(x=>x.Revision).IsConcurrencyToken();});
        model.Entity<PortalStoreItemRow>(b=>{b.ToTable("portal_store_items");b.HasKey(x=>new{x.RealmId,x.ItemId});b.Property(x=>x.RealmId).HasMaxLength(32);b.Property(x=>x.Name).HasMaxLength(255);b.Property(x=>x.Category).HasMaxLength(16);b.Property(x=>x.Slot).HasMaxLength(32);b.Property(x=>x.State).HasMaxLength(16);b.Property(x=>x.Source).HasMaxLength(1000);b.Property(x=>x.PriceRule).HasMaxLength(120);b.HasIndex(x=>new{x.RealmId,x.Included,x.Category,x.Subclass,x.ItemId});b.Property(x=>x.SourceEvidence).HasMaxLength(1000);b.Property(x=>x.PriceOverride).HasMaxLength(60);b.Property(x=>x.Price).HasMaxLength(60);b.Property(x=>x.TemplateJson).HasColumnType("longtext");b.HasIndex(x=>new{x.RealmId,x.State,x.Category,x.ItemLevel,x.ItemId});b.HasIndex(x=>new{x.RealmId,x.Name,x.ItemId});});
        model.Entity<PortalServiceQuoteRow>(b=>
        {
            b.ToTable("portal_service_quotes");b.HasKey(x=>x.Id);b.Property(x=>x.Id).HasMaxLength(32);
            b.Property(x=>x.ActorKey).HasMaxLength(128);b.Property(x=>x.QuoteJson).HasColumnType("longtext");
            b.Property(x=>x.Context).HasColumnType("longtext");b.HasIndex(x=>new{x.ActorKey,x.ExpiresTicks});
        });
        model.Entity<PortalServiceOrderRow>(b=>
        {
            b.Property(x=>x.DisplayName).HasMaxLength(255);
            b.Property(x=>x.ReconcileLease).HasMaxLength(32);
            b.ToTable("portal_service_orders");b.HasKey(x=>x.Id);b.Property(x=>x.Id).HasMaxLength(32);
            b.Property(x=>x.ActorKey).HasMaxLength(128);b.Property(x=>x.ActorId).HasMaxLength(32);b.Property(x=>x.ActorName).HasMaxLength(17);
            b.Property(x=>x.RequestId).HasMaxLength(100);b.Property(x=>x.RequestHash).HasMaxLength(64);b.Property(x=>x.QuoteId).HasMaxLength(32);
            b.Property(x=>x.RealmId).HasMaxLength(32);b.Property(x=>x.Kind).HasMaxLength(32);b.Property(x=>x.CharacterId).HasMaxLength(32);
            b.Property(x=>x.Target).HasMaxLength(120);b.Property(x=>x.Price).HasMaxLength(60);b.Property(x=>x.Status).HasMaxLength(32);
            b.Property(x=>x.Message).HasMaxLength(1000);b.Property(x=>x.NativeRequestId).HasMaxLength(64);b.Property(x=>x.NativeOperationId).HasMaxLength(128);
            b.Property(x=>x.ActiveTargetKey).HasMaxLength(160);b.HasIndex(x=>x.ActiveTargetKey).IsUnique();b.HasIndex(x=>x.QuoteId).IsUnique();
            b.HasIndex(x=>new{x.ActorKey,x.RequestId}).IsUnique();b.HasIndex(x=>new{x.ActorKey,x.CreatedTicks});
        });
        model.Entity<AccountProfileRow>(b=>{b.ToTable("portal_profiles");b.HasKey(x=>x.Id);b.Property(x=>x.Id).HasMaxLength(128);b.Property(x=>x.DisplayName).HasMaxLength(60);b.Property(x=>x.Bio).HasMaxLength(500);b.Property(x=>x.Language).HasMaxLength(5);b.Property(x=>x.Avatar).HasColumnType("mediumtext");b.Property(x=>x.Revision).IsConcurrencyToken();});
        model.Entity<RealmPortal.Native.Security.SecurityDocumentRow>(b=>{b.ToTable("portal_security");b.HasKey(x=>x.Id);b.Property(x=>x.Id).HasMaxLength(64);b.Property(x=>x.Revision).IsConcurrencyToken();b.Property(x=>x.Ciphertext).HasColumnType("longtext");});
        model.Entity<PortalConfigurationRow>(b =>
        {
            b.ToTable("portal_configuration"); b.HasKey(x => x.Id); b.Property(x => x.Version).IsConcurrencyToken();
            b.Property(x => x.Title).HasMaxLength(100); b.Property(x => x.Theme).HasMaxLength(32);
            b.Property(x => x.ClaimExpiry).HasMaxLength(32); b.Property(x => x.TradeFee).HasMaxLength(60);
            b.Property(x=>x.PaymentCurrency).HasMaxLength(3).HasDefaultValue("EUR");
            b.Property(x=>x.WelcomeJson).HasColumnType("longtext");
            b.Property(x=>x.ProfessionJson).HasColumnType("longtext");
            b.Property(x => x.LegacyImportSha256).HasMaxLength(64);
            b.ComplexProperty(x => x.Policies, p => {p.Property(x => x.RewardTimeZone).HasMaxLength(100);p.Property(x=>x.DailyRewardAmount).HasDefaultValue(1);});
        });
        model.Entity<PortalRealmRow>(b => { b.ToTable("portal_realms"); b.HasKey(x => x.Id); b.Property(x => x.Id).HasMaxLength(32); b.Property(x => x.Name).HasMaxLength(80); b.Property(x => x.Host).HasMaxLength(255); b.Property(x => x.Username).HasMaxLength(17); });
        model.Entity<PortalPriceRow>(b => { b.ToTable("portal_prices"); b.HasKey(x => x.Id); b.Property(x => x.Id).HasMaxLength(64); b.Property(x => x.Amount).HasMaxLength(60); });
        model.Entity<PortalServiceRow>(b => { b.ToTable("portal_services"); b.HasKey(x => x.Id); b.Property(x => x.Id).HasMaxLength(64); });
        model.Entity<PortalProviderRow>(b => { b.ToTable("portal_providers"); b.HasKey(x => x.Id); b.Property(x => x.Id).HasMaxLength(32); b.Property(x => x.Name).HasMaxLength(80); b.Property(x => x.Status).HasMaxLength(100); b.Property(x => x.Environment).HasMaxLength(16); b.Property(x => x.ClientId).HasMaxLength(256); b.Property(x=>x.WebhookId).HasMaxLength(128); });
        model.Entity<PortalPackageRow>(b=>{b.ToTable("portal_packages");b.HasKey(x=>x.Id);b.Property(x=>x.Id).HasMaxLength(32);b.Property(x=>x.Name).HasMaxLength(100);b.Property(x=>x.Shards).HasMaxLength(60);b.Property(x=>x.Amount).HasMaxLength(20);});
        model.Entity<PortalPaymentRow>(b=>{b.ToTable("portal_payments");b.HasKey(x=>x.Id);b.Property(x=>x.Id).HasMaxLength(32);b.Property(x=>x.ActorKey).HasMaxLength(128);b.Property(x=>x.RequestId).HasMaxLength(128);b.Property(x=>x.RequestHash).HasMaxLength(64);b.Property(x=>x.ProviderId).HasMaxLength(32);b.Property(x=>x.Environment).HasMaxLength(16);b.Property(x=>x.ClientId).HasMaxLength(256);b.Property(x=>x.PackageId).HasMaxLength(32);b.Property(x=>x.Name).HasMaxLength(100);b.Property(x=>x.Shards).HasMaxLength(60);b.Property(x=>x.Currency).HasMaxLength(3);b.Property(x=>x.Status).HasMaxLength(32);b.Property(x=>x.ExternalId).HasMaxLength(128);b.Property(x=>x.TransactionId).HasMaxLength(128);b.Property(x=>x.CheckoutUrl).HasMaxLength(2048);b.HasIndex(x=>new{x.ActorKey,x.RequestId}).IsUnique();b.HasIndex(x=>new{x.ProviderId,x.Environment,x.ExternalId}).IsUnique();b.HasIndex(x=>new{x.ProviderId,x.Environment,x.TransactionId}).IsUnique();b.HasIndex(x=>new{x.ActorKey,x.CreatedTicks});});
        model.Entity<PortalWalletRow>(b=>{b.ToTable("portal_wallets");b.HasKey(x=>x.Id);b.Property(x=>x.Id).HasMaxLength(128);b.Property(x=>x.Total).HasMaxLength(60);});
        model.Entity<PortalLedgerRow>(b=>{b.ToTable("portal_ledger");b.HasKey(x=>x.Id);b.Property(x=>x.Id).HasMaxLength(64);b.Property(x=>x.ActorKey).HasMaxLength(128);b.Property(x=>x.PaymentId).HasMaxLength(32);b.Property(x=>x.Label).HasMaxLength(160);b.Property(x=>x.Amount).HasMaxLength(61);b.HasIndex(x=>new{x.ActorKey,x.AtTicks});b.HasIndex(x=>x.PaymentId).IsUnique();});
        model.Entity<PortalPaymentEventRow>(b=>{b.ToTable("portal_payment_events");b.HasKey(x=>x.Id);b.Property(x=>x.Id).HasMaxLength(256);b.Property(x=>x.PaymentId).HasMaxLength(32);b.Property(x=>x.BodyHash).HasMaxLength(64);b.Property(x=>x.Kind).HasMaxLength(32);});
        model.Entity<PortalSecretRow>(b => { b.ToTable("portal_secrets"); b.HasKey(x => x.Id); b.Property(x => x.Id).HasMaxLength(64); });
        model.Entity<PortalReceiptRow>(b =>
        {
            b.ToTable("portal_receipts"); b.HasKey(x => x.Id); b.Property(x => x.Id).HasMaxLength(160);
            b.Property(x => x.ActorId).HasMaxLength(32); b.Property(x => x.RequestId).HasMaxLength(128); b.Property(x => x.Hash).HasMaxLength(64);
            b.Property(x => x.RealmId).HasMaxLength(32); b.Property(x => x.CharacterId).HasMaxLength(32); b.Property(x => x.Action).HasMaxLength(160);
            b.Property(x => x.Status).HasMaxLength(32); b.Property(x => x.NativeJobId).HasMaxLength(128);
            b.Property(x=>x.ContextJson).HasColumnType("longtext");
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
    public string PaymentCurrency {get;set;}="EUR";
    public string? WelcomeJson {get;set;}
    public string? ProfessionJson {get;set;}
}
public interface IPortalKeyedRow { string Id { get; set; } }
public sealed class PortalRealmRow : IPortalKeyedRow { public int Ordinal { get; set; } public string Id { get; set; } = ""; public string Name { get; set; } = ""; public string Host { get; set; } = ""; public int Port { get; set; } public bool Enabled { get; set; } public string Username { get; set; } = ""; }
public sealed class PortalPriceRow : IPortalKeyedRow { public string Id { get; set; } = ""; public string Amount { get; set; } = "0"; }
public sealed class PortalServiceRow : IPortalKeyedRow { public string Id { get; set; } = ""; public bool Enabled { get; set; } }
public sealed class PortalProviderRow : IPortalKeyedRow { public int Ordinal { get; set; } public string Id { get; set; } = ""; public string Name { get; set; } = ""; public bool Enabled { get; set; } public string Status { get; set; } = ""; public string Environment { get; set; } = "sandbox"; public string ClientId { get; set; } = ""; public string WebhookId {get;set;}=""; }
public sealed class PortalSecretRow : IPortalKeyedRow { public string Id { get; set; } = ""; public string Ciphertext { get; set; } = ""; }
public sealed class PortalReceiptRow : IPortalKeyedRow
{
    public string Id { get; set; } = ""; public string ActorId { get; set; } = ""; public string RequestId { get; set; } = ""; public string Hash { get; set; } = "";
    public string RealmId { get; set; } = ""; public string? CharacterId { get; set; } public string Action { get; set; } = ""; public string Reason { get; set; } = "";
    public string Status { get; set; } = ""; public string Message { get; set; } = ""; public long AtTicks { get; set; } public string? NativeJobId { get; set; }
    public string? ContextJson {get;set;}
}
public sealed class PortalAuditRow { public long Id { get; set; } public string RealmId { get; set; } = ""; public string Actor { get; set; } = ""; public string Action { get; set; } = ""; public string Reason { get; set; } = ""; public string Result { get; set; } = ""; public long AtTicks { get; set; } }

public sealed class PortalDesignTimeFactory : IDesignTimeDbContextFactory<PortalDbContext>
{
    public PortalDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<PortalDbContext>().UseMySql(
        Environment.GetEnvironmentVariable("PORTAL_MIGRATION_CONNECTION") ?? "Server=localhost;Database=realmportal;User=realmportal;Password=design-time-only",
        new MySqlServerVersion(new Version(8, 4, 0))).Options);
}
