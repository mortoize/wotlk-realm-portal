namespace RealmPortal.Native.Persistence;

public sealed class PortalPackageRow : IPortalKeyedRow
{public string Id{get;set;}="";public int Ordinal{get;set;}public string Name{get;set;}="";public string Shards{get;set;}="0";public string Amount{get;set;}="0";public bool Enabled{get;set;}}
public sealed class PortalPaymentRow
{
 public string Id{get;set;}="";public string ActorKey{get;set;}="";public string RequestId{get;set;}="";public string RequestHash{get;set;}="";public string ProviderId{get;set;}="";public string Environment{get;set;}="sandbox";public string ClientId{get;set;}="";public string PackageId{get;set;}="";public string Name{get;set;}="";public string Shards{get;set;}="0";public long AmountMinor{get;set;}public string Currency{get;set;}="EUR";public string Status{get;set;}="creating";public string? ExternalId{get;set;}public string? TransactionId{get;set;}public string? CheckoutUrl{get;set;}public long CreatedTicks{get;set;}public long UpdatedTicks{get;set;}
}
public sealed class PortalWalletRow {public string Id{get;set;}="";public string Total{get;set;}="0";public bool NeedsReview{get;set;}}
public sealed class PortalLedgerRow {public string Id{get;set;}="";public string ActorKey{get;set;}="";public string PaymentId{get;set;}="";public string Label{get;set;}="";public string Amount{get;set;}="0";public long AtTicks{get;set;}}
public sealed class PortalPaymentEventRow {public string Id{get;set;}="";public string PaymentId{get;set;}="";public string BodyHash{get;set;}="";public string Kind{get;set;}="";public long AtTicks{get;set;}}
