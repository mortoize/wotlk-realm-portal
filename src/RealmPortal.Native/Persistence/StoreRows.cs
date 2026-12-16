namespace RealmPortal.Native.Persistence;

public sealed class PortalStorePolicyRow
{
 public string RealmId{get;set;}="";
 public int Revision{get;set;}
 public string CatalogVersion{get;set;}="";
 public long? RefreshedTicks{get;set;}
 public string PolicyJson{get;set;}="{}";
 public string SourceFingerprint{get;set;}="";
 public string? RefreshLease{get;set;}
 public long RefreshUntilTicks{get;set;}
}
public sealed class PortalStoreItemRow
{
 public string RealmId{get;set;}="";
 public int ItemId{get;set;}
 public string Name{get;set;}="";
 public string Category{get;set;}="";
 public string Slot{get;set;}="";
 public int Subclass{get;set;}
 public int SourceMask{get;set;}
 public bool Included{get;set;}=true;
 public string PriceRule{get;set;}="";
 public int Quality{get;set;}
 public int ItemLevel{get;set;}
 public int RequiredLevel{get;set;}
 public long ClassMask{get;set;}
 public string State{get;set;}="review";
 public string Source{get;set;}="";
 public string SourceEvidence{get;set;}="";
 public bool Disabled{get;set;}
 public string? PriceOverride{get;set;}
 public string? Price{get;set;}
 public string TemplateJson{get;set;}="{}";
}

public sealed class PortalStoreSetRow
{
 public string RealmId{get;set;}="";
 public string Id{get;set;}="";
 public string Name{get;set;}="";
 public int Revision{get;set;}
 public bool Enabled{get;set;}
 public string DefinitionJson{get;set;}="{}";
}
