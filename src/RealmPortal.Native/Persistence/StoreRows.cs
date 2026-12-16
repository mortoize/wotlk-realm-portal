namespace RealmPortal.Native.Persistence;

public sealed class PortalStorePolicyRow
{
 public string RealmId{get;set;}="";
 public int Revision{get;set;}
 public string CatalogVersion{get;set;}="";
 public long? RefreshedTicks{get;set;}
 public string PolicyJson{get;set;}="{}";
}
public sealed class PortalStoreItemRow
{
 public string RealmId{get;set;}="";
 public int ItemId{get;set;}
 public string Name{get;set;}="";
 public string Category{get;set;}="";
 public string Slot{get;set;}="";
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
