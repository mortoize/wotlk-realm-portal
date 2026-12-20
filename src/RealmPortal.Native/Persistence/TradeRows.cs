using Microsoft.EntityFrameworkCore;
namespace RealmPortal.Native.Persistence;

public sealed class PortalTradeListingRow
{
    public string Id { get; set; } = "";
    public string RealmId { get; set; } = "";
    public string Kind { get; set; } = "";
    public string Name { get; set; } = "";
    public string SellerKey { get; set; } = "";
    public string SellerId { get; set; } = "";
    public string SellerName { get; set; } = "";
    public string SourceCharacter { get; set; } = "";
    public string? BuyerKey { get; set; }
    public string? BuyerId { get; set; }
    public string? ReceiverCharacter { get; set; }
    public string? OrderId { get; set; }
    public string Quantity { get; set; } = "";
    public string Price { get; set; } = "";
    public string PriceSort { get; set; } = "";
    public string Fee { get; set; } = "";
    public string? ItemId { get; set; }
    public string Status { get; set; } = "reserving";
    public string Message { get; set; } = "";
    public string? ActiveAssetKey { get; set; }
    public int Revision { get; set; } = 1;
    public long CreatedTicks { get; set; }
    public long ExpiresTicks { get; set; }
}
public sealed class PortalTradeEscrowRow
{
    public string Id { get; set; } = "";
    public string SnapshotJson { get; set; } = "";
    public string NativePayload { get; set; } = "";
    public string? CustodyProof { get; set; }
    public string? DispositionProof { get; set; }
}
public sealed class PortalTradeOperationRow
{
    public string Id { get; set; } = "";
    public string ListingId { get; set; } = "";
    public string ActorKey { get; set; } = "";
    public string ActorId { get; set; } = "";
    public string ActorName { get; set; } = "";
    public string RequestId { get; set; } = "";
    public string RequestJson { get; set; } = "";
    public string Action { get; set; } = "";
    public string Status { get; set; } = "ready";
    public string? Proof { get; set; }
    public string? Lease { get; set; }
    public long LeaseUntilTicks { get; set; }
    public long UpdatedTicks { get; set; }
}
public sealed class PortalTradePolicyRow
{
    public string RealmId { get; set; } = "";
    public bool Items { get; set; } = true;
    public bool Gold { get; set; } = true;
    public bool Characters { get; set; } = true;
    public int Revision { get; set; } = 1;
}
internal static class TradeModel
{
    public static void Configure(ModelBuilder model)
    {
        model.Entity<PortalTradeListingRow>(b =>
        {
            b.ToTable("portal_trade_listings"); b.HasKey(x => x.Id);
            b.Property(x => x.Id).HasMaxLength(32); b.Property(x => x.RealmId).HasMaxLength(32);
            b.Property(x => x.Kind).HasMaxLength(16); b.Property(x => x.Name).HasMaxLength(255);
            b.Property(x => x.SellerKey).HasMaxLength(128); b.Property(x => x.SellerId).HasMaxLength(32); b.Property(x => x.SellerName).HasMaxLength(60);
            b.Property(x => x.SourceCharacter).HasMaxLength(32); b.Property(x => x.BuyerKey).HasMaxLength(128); b.Property(x => x.BuyerId).HasMaxLength(32);
            b.Property(x => x.ReceiverCharacter).HasMaxLength(32); b.Property(x => x.OrderId).HasMaxLength(32);
            b.Property(x => x.Quantity).HasMaxLength(50); b.Property(x => x.Price).HasMaxLength(50); b.Property(x => x.Fee).HasMaxLength(50);
            b.Property(x => x.PriceSort).HasMaxLength(50); b.Property(x => x.ItemId).HasMaxLength(32);
            b.Property(x => x.Status).HasMaxLength(32); b.Property(x => x.Message).HasMaxLength(1000);
            b.Property(x => x.ActiveAssetKey).HasMaxLength(200); b.HasIndex(x => x.ActiveAssetKey).IsUnique();
            b.Property(x => x.Revision).IsConcurrencyToken();
            b.HasIndex(x => new { x.RealmId, x.Status, x.Kind, x.CreatedTicks, x.Id });
            b.HasIndex(x => new { x.RealmId, x.Status, x.PriceSort, x.Id });
            b.HasIndex(x => new { x.SellerKey, x.RealmId, x.CreatedTicks });
            b.HasIndex(x => new { x.BuyerKey, x.RealmId, x.CreatedTicks });
            b.HasIndex(x => new { x.Status, x.ExpiresTicks });
        });
        model.Entity<PortalTradeEscrowRow>(b =>
        {
            b.ToTable("portal_trade_escrows"); b.HasKey(x => x.Id); b.Property(x => x.Id).HasMaxLength(32);
            b.Property(x => x.SnapshotJson).HasColumnType("longtext"); b.Property(x => x.NativePayload).HasColumnType("longtext");
            b.Property(x => x.CustodyProof).HasMaxLength(255); b.Property(x => x.DispositionProof).HasMaxLength(255);
            b.HasOne<PortalTradeListingRow>().WithOne().HasForeignKey<PortalTradeEscrowRow>(x => x.Id).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<PortalTradeOperationRow>(b =>
        {
            b.ToTable("portal_trade_operations"); b.HasKey(x => x.Id); b.Property(x => x.Id).HasMaxLength(32);
            b.Property(x => x.ListingId).HasMaxLength(32); b.Property(x => x.ActorKey).HasMaxLength(128); b.Property(x => x.ActorId).HasMaxLength(32);
            b.Property(x => x.ActorName).HasMaxLength(60); b.Property(x => x.RequestId).HasMaxLength(100);
            b.Property(x => x.RequestJson).HasColumnType("longtext"); b.Property(x => x.Action).HasMaxLength(16); b.Property(x => x.Status).HasMaxLength(16);
            b.Property(x => x.Proof).HasMaxLength(255); b.Property(x => x.Lease).HasMaxLength(32);
            b.HasIndex(x => new { x.ActorKey, x.RequestId }).IsUnique();
            b.HasIndex(x => new { x.Status, x.LeaseUntilTicks, x.UpdatedTicks }); b.HasIndex(x => x.ListingId);
            b.HasOne<PortalTradeListingRow>().WithMany().HasForeignKey(x => x.ListingId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<PortalTradePolicyRow>(b =>
        {
            b.ToTable("portal_trade_policies"); b.HasKey(x => x.RealmId); b.Property(x => x.RealmId).HasMaxLength(32);
            b.Property(x => x.Revision).IsConcurrencyToken();
        });
    }
}
