namespace RealmPortal.Contracts;

public sealed record MovementCharacter(string Realm,string Guid,string Name,int Level,string Class,bool Online,bool IsBot,int Revision);
public sealed record MovementScope(MovementCharacter[] Characters,string Price,string SourceShards,string[] Blockers,bool ExecutionAvailable,bool Synthetic,int PolicyRevision,string[] Consequences);
public sealed record MovementPlan(string Kind,string SourceId,string SourceName,string TargetId,string TargetName,MovementScope Scope,string Hash,DateTimeOffset ExpiresAt);
public sealed record MovementInfo(string Id,string Kind,string Status,int Revision,DateTimeOffset CreatedAt,DateTimeOffset ExpiresAt,bool IsSource,string SourceName,string? TargetName,MovementPlan? Plan,bool SourceApproved,bool TargetApproved,string? Invitation=null);
public sealed record MovementAvailability(bool Transfer,bool Merge,bool Synthetic);
public sealed record MovementPage(MovementInfo[] Rows,int Total,int Page,int Pages,MovementAvailability? Availability=null);
public sealed record CreateMovementRequest(string RequestId,string Kind,string Realm="",string? CharacterId=null);
public sealed record JoinMovementRequest(string Invitation);
public sealed record MovementAction(string Id,int Revision,string Action,string PlanHash="",string Password="",string Code="");
public interface IPortalAccountMovements
{
    Task<MovementPage> GetMovementsAsync(PortalActor actor,int page=1,CancellationToken token=default);
    Task<MovementInfo> GetMovementAsync(PortalActor actor,string id,CancellationToken token=default);
    Task<MovementInfo> CreateMovementAsync(PortalActor actor,CreateMovementRequest request,CancellationToken token=default);
    Task<MovementInfo> JoinMovementAsync(PortalActor actor,JoinMovementRequest request,CancellationToken token=default);
    Task<MovementInfo> ActOnMovementAsync(PortalActor actor,MovementAction request,CancellationToken token=default);
}
