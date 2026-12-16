using System.Globalization;
using RealmPortal.Contracts;
namespace RealmPortal.Web.Services;

public sealed partial class HttpPortalBackend
{
 private static string StoreParameters(StoreQuery q)=>string.Join('&',new Dictionary<string,string?>
 {
  ["realm"]=q.RealmId,["search"]=q.Search,["category"]=q.Category,["quality"]=q.Quality?.ToString(CultureInfo.InvariantCulture),["slot"]=q.Slot,["minItemLevel"]=q.MinItemLevel?.ToString(CultureInfo.InvariantCulture),["maxItemLevel"]=q.MaxItemLevel?.ToString(CultureInfo.InvariantCulture),["usable"]=q.Usable.ToString(),["character"]=q.CharacterId,["sort"]=q.Sort,["descending"]=q.Descending.ToString(),["page"]=q.Page.ToString(CultureInfo.InvariantCulture),["pageSize"]=q.PageSize.ToString(CultureInfo.InvariantCulture),["state"]=q.State
 }.Where(x=>x.Value is not null).Select(x=>Uri.EscapeDataString(x.Key)+"="+Uri.EscapeDataString(x.Value!)));
 public Task<StorePage> GetStoreAsync(PortalActor actor,StoreQuery query,CancellationToken token=default)=>Send<StorePage>("v1/store?"+StoreParameters(query),actor,token:token);
 public Task<StoreAdministration> GetStoreAdministrationAsync(PortalActor actor,string realm,CancellationToken token=default)=>Send<StoreAdministration>("v1/store/admin/"+Uri.EscapeDataString(realm),actor,token:token);
 public Task<StoreReviewPage> GetStoreReviewAsync(PortalActor actor,StoreQuery query,CancellationToken token=default)=>Send<StoreReviewPage>("v1/store/review?"+StoreParameters(query),actor,token:token);
 public Task<StoreAdministration> RefreshStoreAsync(PortalActor actor,string realm,int expectedRevision,CancellationToken token=default)=>Send<StoreAdministration>("v1/store/admin/"+Uri.EscapeDataString(realm)+"/refresh",actor,new StoreRefreshRequest(expectedRevision),token);
 public Task<StoreAdministration> SaveStorePolicyAsync(PortalActor actor,string realm,StorePolicy policy,CancellationToken token=default)=>Send<StoreAdministration>("v1/store/admin/"+Uri.EscapeDataString(realm)+"/policy",actor,policy,token);
 public Task<StoreAdministration> SaveStoreItemAsync(PortalActor actor,string realm,StoreItemUpdate update,CancellationToken token=default)=>Send<StoreAdministration>("v1/store/admin/"+Uri.EscapeDataString(realm)+"/item",actor,update,token);
}
