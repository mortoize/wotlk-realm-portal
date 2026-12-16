namespace RealmPortal.Native.Persistence;

public sealed class PortalServiceQuoteRow
{
    public string Id { get; set; } = "";
    public string ActorKey { get; set; } = "";
    public string QuoteJson { get; set; } = "";
    public string Context { get; set; } = "";
    public int SettingsRevision { get; set; }
    public long ExpiresTicks { get; set; }
}

public sealed class PortalServiceOrderRow
{
    public string Id { get; set; } = "";
    public string ActorKey { get; set; } = "";
    public string ActorId { get; set; } = "";
    public string ActorName { get; set; } = "";
    public string RequestId { get; set; } = "";
    public string RequestHash { get; set; } = "";
    public string QuoteId { get; set; } = "";
    public string RealmId { get; set; } = "";
    public string Kind { get; set; } = "";
    public string? CharacterId { get; set; }
    public string Target { get; set; } = "";
    public string? DisplayName {get;set;}
    public string Price { get; set; } = "0";
    public string Status { get; set; } = "held";
    public string Message { get; set; } = "";
    public string NativeRequestId { get; set; } = "";
    public string? NativeOperationId { get; set; }
    public string? ActiveTargetKey { get; set; }
    public long CreatedTicks { get; set; }
    public long UpdatedTicks { get; set; }
    public bool? CanCancel {get;set;}
    public string? ReconcileLease {get;set;}
    public long ReconcileUntilTicks {get;set;}
}
