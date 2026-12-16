namespace RealmPortal.Contracts;

public sealed record StoreQuery(string RealmId,string Search="",string Category="all",int? Quality=null,string Slot="all",int? MinItemLevel=null,int? MaxItemLevel=null,bool Usable=false,string? CharacterId=null,string Sort="name",bool Descending=false,int Page=1,int PageSize=20,string State="all");
public sealed record StorePolicy(bool Enabled=false,string DefaultPrice="0",string TriumphPrice="0",string FrostPrice="0",int Revision=0);
public sealed record StoreProduct(int ItemId,string Name,string Category,string Slot,int Quality,int ItemLevel,int RequiredLevel,string Binding,string Source,string? Price,bool CanBuy,string Reason,int LearnSpellId=0);
public sealed record StorePage(StoreProduct[] Rows,int Total,int Page,int PageSize,int Pages,string CatalogVersion,bool Enabled,bool Synthetic=false);
public sealed record StoreReviewProduct(StoreProduct Product,string State,string? PriceOverride,bool Disabled,string SourceEvidence);
public sealed record StoreAdministration(StorePolicy Policy,string CatalogVersion,DateTimeOffset? RefreshedAt,int Total,int Approved,int Excluded,int Review,int Unpriced);
public sealed record StoreReviewPage(StoreReviewProduct[] Rows,int Total,int Page,int PageSize,int Pages);
public sealed record StoreItemUpdate(int ItemId,int ExpectedRevision,string? PriceOverride=null,bool Disabled=false,string SourceEvidence="");
public sealed record StoreRefreshRequest(int ExpectedRevision);
public interface IPortalStore
{
 Task<StorePage> GetStoreAsync(PortalActor actor,StoreQuery query,CancellationToken token=default);
 Task<StoreAdministration> GetStoreAdministrationAsync(PortalActor actor,string realm,CancellationToken token=default);
 Task<StoreReviewPage> GetStoreReviewAsync(PortalActor actor,StoreQuery query,CancellationToken token=default);
 Task<StoreAdministration> RefreshStoreAsync(PortalActor actor,string realm,int expectedRevision,CancellationToken token=default);
 Task<StoreAdministration> SaveStorePolicyAsync(PortalActor actor,string realm,StorePolicy policy,CancellationToken token=default);
 Task<StoreAdministration> SaveStoreItemAsync(PortalActor actor,string realm,StoreItemUpdate update,CancellationToken token=default);
}
