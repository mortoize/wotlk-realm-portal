using RealmPortal.Contracts;
namespace RealmPortal.Dummy;
public sealed partial class DummyEngine:IPortalPlayerServices
{
 private bool OwnsAccess(AccountState state,string realm,string kind)=>kind is "dm" or "pb"&&state.Orders.Any(o=>o.RealmId==realm&&o.Status=="success"&&quotes.GetValueOrDefault(o.QuoteId)?.Kind==kind);
 public Task<PlayerServiceCatalog> GetPlayerServicesAsync(PortalActor actor,string realm,CancellationToken token=default)
 {
  token.ThrowIfCancellationRequested();lock(gate){var state=State(actor);if(!settings.Realms.Any(r=>r.Id==realm&&r.Enabled))throw new DemoException("A realm nem elérhető.",404);
   var catalog=DummyProfessionCatalog(realm);
   return Task.FromResult(new PlayerServiceCatalog(realm,ServicePricing.ServiceKeys.Where(k=>k is not ("merge" or "transfer")&&!OwnsAccess(state,realm,k)).Select(k=>new PlayerServiceInfo(k,settings.Services.GetValueOrDefault(k)&&(k is not ("profession" or "recipes")||catalog.Ready),"")).ToArray(),catalog));}
 }
 public Task<FastForwardReservationPage> GetFastForwardReservationsAsync(PortalActor actor,string realm,string? before=null,CancellationToken token=default)
 {token.ThrowIfCancellationRequested();lock(gate){State(actor);return Task.FromResult(new FastForwardReservationPage(realm,[],false,null));}}
}
