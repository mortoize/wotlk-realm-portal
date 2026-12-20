using RealmPortal.Contracts;
namespace RealmPortal.Web.Services;

public sealed partial class HttpPortalBackend
{
    public Task<MovementPage> GetMovementsAsync(PortalActor actor,int page=1,CancellationToken token=default)=>Send<MovementPage>("v1/account-movements?page="+page,actor,token:token);
    public Task<MovementInfo> GetMovementAsync(PortalActor actor,string id,CancellationToken token=default)=>Send<MovementInfo>("v1/account-movements/detail?id="+Uri.EscapeDataString(id),actor,token:token);
    public Task<MovementInfo> CreateMovementAsync(PortalActor actor,CreateMovementRequest request,CancellationToken token=default)=>Send<MovementInfo>("v1/account-movements/create",actor,request,token);
    public Task<MovementInfo> JoinMovementAsync(PortalActor actor,JoinMovementRequest request,CancellationToken token=default)=>Send<MovementInfo>("v1/account-movements/join",actor,request,token);
    public Task<MovementInfo> ActOnMovementAsync(PortalActor actor,MovementAction request,CancellationToken token=default)=>Send<MovementInfo>("v1/account-movements/actions",actor,request,token);
}
