namespace RealmPortal.Contracts;

public sealed record StoreQuery(string RealmId,string Search="",string Category="all",int? Quality=null,string Slot="all",int? MinItemLevel=null,int? MaxItemLevel=null,bool Usable=false,string? CharacterId=null,string Sort="name",bool Descending=false,int Page=1,int PageSize=20,string State="all",string Taxon="all",string Source="all");
public sealed record StorePolicy(bool Enabled=false,string DefaultPrice="0",string TriumphPrice="0",string FrostPrice="0",int Revision=0,StoreRule[]? Rules=null);
public sealed record StoreProduct(int ItemId,string Name,string Category,string Slot,int Quality,int ItemLevel,int RequiredLevel,string Binding,string Source,string? Price,bool CanBuy,string Reason,int LearnSpellId=0,string Taxon="",string PriceRule="",StoreOrigin[]? Origins=null,bool IsHeroic=false,string Faction="");
public sealed record StorePage(StoreProduct[] Rows,int Total,int Page,int PageSize,int Pages,string CatalogVersion,bool Enabled,bool Synthetic=false,int PolicyRevision=0,int[]? Qualities=null,bool Refreshing=false);
public sealed record StoreReviewProduct(StoreProduct Product,string State,string? PriceOverride,bool Disabled,string SourceEvidence);
public sealed record StoreAdministration(StorePolicy Policy,string CatalogVersion,DateTimeOffset? RefreshedAt,int Total,int Approved,int Excluded,int Review,int Unpriced,int Included=0);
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

public sealed record StoreOrigin(string Kind,int MapId=0,string Label="",int Triumph=0,int Frost=0,string Copper="0",bool OtherCost=false);
public sealed record StoreRule(string Id,string Name,bool Enabled=true,bool Include=true,string[]? Categories=null,string[]? Taxa=null,int[]? Qualities=null,int MinItemLevel=0,int MaxItemLevel=999,string[]? Sources=null,int[]? MapIds=null,int[]? ItemIds=null,string[]? Slots=null,string PriceMode="inherit",string Value="0",int ReferenceItemLevel=200,int ItemLevelStep=13,int HeroicBonusPercent=20);
public sealed record StorePriceChange(StoreProduct Product,string? PreviousPrice);
public sealed record StorePolicyPreview(int Candidates,int Included,int Priced,StoreReviewProduct[] Examples,int Increased=0,int Decreased=0,int Unchanged=0,int Added=0,int Removed=0,int Overrides=0,StorePriceChange[]? PriceChanges=null);
public sealed record StoreSetLine(int ItemId,int Quantity=1,string Slot="");
public sealed record StoreSetDefinition(string Id,string Name,int Revision=0,bool Enabled=false,string? PriceOverride=null,string ClassKey="all",string Spec="",string Origin="",StoreSetLine[]? Lines=null);
public sealed record StoreSetMember(StoreSetLine Line,StoreProduct? Product,string Reason="");
public sealed record StoreSetProduct(StoreSetDefinition Definition,string? Price,bool CanBuy,string Reason,StoreSetMember[] Members,string CatalogVersion,int PolicyRevision);
public sealed record StoreSetPage(StoreSetProduct[] Rows,int Total,int Page,int Pages,bool Enabled=true,bool Refreshing=false);
public sealed record StoreSetDelete(string Id,int Revision);
public sealed record StoreFfImport(string? CharacterId=null,FastForwardOptions? Profile=null,string? JobId=null);
public interface IPortalStoreEditor
{
 Task<StorePolicyPreview> PreviewStorePolicyAsync(PortalActor actor,string realm,StorePolicy policy,CancellationToken token=default);
 Task<StoreSetPage> GetStoreSetsAsync(PortalActor actor,StoreQuery query,bool admin=false,CancellationToken token=default);
 Task<StoreSetProduct> PreviewStoreSetAsync(PortalActor actor,string realm,StoreSetDefinition input,CancellationToken token=default);
 Task<StoreSetDefinition> SaveStoreSetAsync(PortalActor actor,string realm,StoreSetDefinition input,CancellationToken token=default);
 Task DeleteStoreSetAsync(PortalActor actor,string realm,StoreSetDelete input,CancellationToken token=default);
 Task<StoreSetDefinition> ImportStoreFfAsync(PortalActor actor,string realm,StoreFfImport input,CancellationToken token=default);
}
