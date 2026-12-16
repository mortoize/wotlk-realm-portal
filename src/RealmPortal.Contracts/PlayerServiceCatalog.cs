namespace RealmPortal.Contracts;

public sealed record PlayerServiceCatalog(string RealmId,PlayerServiceInfo[] Services,ProfessionCatalogInfo? Professions=null);
public sealed record FastForwardReservation(string JobId,string Status,int ClassId,int Level,string Gear,string Spec,string CharacterName,DateTimeOffset? CreatedAt);
public sealed record FastForwardReservationPage(string RealmId,FastForwardReservation[] Jobs,bool HasMore,string? NextBefore);
public interface IPortalPlayerServices
{
 Task<PlayerServiceCatalog> GetPlayerServicesAsync(PortalActor actor,string realm,CancellationToken token=default);
 Task<FastForwardReservationPage> GetFastForwardReservationsAsync(PortalActor actor,string realm,string? before=null,CancellationToken token=default);
}
