using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using RealmPortal.Contracts;
using RealmPortal.Native.Security;

namespace RealmPortal.Native.Movements;

public interface IMovementGateway
{
    Task<MovementAvailability> Availability(CancellationToken token)=>Task.FromResult(new MovementAvailability(false,false,false));
    Task Authorize(PortalActor actor,CancellationToken token);
    Task<MovementScope> Preview(MovementRow request,CancellationToken token);
    Task Execute(MovementRow request,MovementPlan plan,CancellationToken token);
}
public sealed class AccountMovementService(IMovementStore store,IMovementGateway gateway,IGameSecurityStore accounts,AccountSecurityService security,Func<SecurityProtector> protector,TimeProvider time):IPortalAccountMovements
{
    private DateTimeOffset Now=>time.GetUtcNow();
    private static string Hash(string value)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private async Task Authorize(PortalActor actor,CancellationToken token)
    {if(actor.SecurityOnly)throw new DemoException("Előbb fejezd be a TOTP párosítását.",403);await gateway.Authorize(actor,token);if(actor.AuthDomainId.Length is <1 or >64||actor.AccountId.Length>32)throw new DemoException("Az accountazonosító beállítása nem támogatott.",503);_ = await Account(actor.AuthDomainId,actor.AccountId,token);}
    private async Task<GameSecurityAccount> Account(string domain,string id,CancellationToken token)
    {var a=await accounts.FindIdAsync(id,token);if(a is null||a.Domain!=domain||a.Technical||a.Blocked)throw new DemoException("Az account nem vehet részt ebben a műveletben.",403);return a;}
    private static MovementPlan? Plan(MovementRow row)=>row.PlanJson is null?null:JsonSerializer.Deserialize<MovementPlan>(row.PlanJson);
    private MovementInfo Project(PortalActor actor,MovementRow row,bool details=true)
    {
        var plan=Plan(row);var valid=plan is not null&&(row.Status is "completed" or "executing"||plan.ExpiresAt>Now&&row.ExpiresTicks>Now.UtcTicks&&!MovementRules.Terminal(row));
        var source=valid&&row.SourceApproval==row.PlanHash&&row.PlanHash.Length>0;var target=valid&&row.TargetApproval==row.PlanHash&&row.PlanHash.Length>0;
        var status=row.ExpiresTicks<=Now.UtcTicks&&!MovementRules.Terminal(row)&&row.Status!="executing"?"expired":plan is not null&&plan.ExpiresAt<=Now&&row.Status is "review" or "approved"?"review":row.Status;
        return new(row.Id,row.Kind,status,row.Revision,new(row.CreatedTicks,TimeSpan.Zero),new(row.ExpiresTicks,TimeSpan.Zero),actor.AccountId==row.SourceId,row.SourceName,row.TargetName,details?plan:null,source,target,details&&actor.AccountId==row.SourceId&&row.TargetId is null&&status=="invitation"?protector().Unprotect(row.InvitationCipher):null);
    }
    public async Task<MovementPage> GetMovementsAsync(PortalActor actor,int page=1,CancellationToken token=default)
    {await Authorize(actor,token);if(page is <1 or >10000)throw new DemoException("Érvénytelen oldalszám.");var result=await store.Browse(actor,page,token);var pages=Math.Max(1,(result.Total+24)/25);return new(result.Rows.Select(r=>Project(actor,r,false)).ToArray(),result.Total,Math.Min(page,pages),pages,await gateway.Availability(token));}
    public async Task<MovementInfo> GetMovementAsync(PortalActor actor,string id,CancellationToken token=default)
    {
        await Authorize(actor,token);var row=await store.Find(actor,id,token);var view=Project(actor,row);
        if(row.TargetId is not null&&row.PlanHash.Length>0&&!MovementRules.Terminal(row)&&row.Status!="executing"){
            try{
                var fresh=await Preview(row,view.Plan!.ExpiresAt,token);
                if(fresh.Plan.Hash!=row.PlanHash)return Stale("Az account adatai megváltoztak. Kérj új előnézetet.");
            }catch(DemoException e)when(e.StatusCode is 403 or 404 or 409 or 503){return Stale(e.Message);}
        }
        return view;
        MovementInfo Stale(string message)=>view with{Status="review",SourceApproved=false,TargetApproved=false,Plan=view.Plan is {} p?p with{Hash="",Scope=p.Scope with{Blockers=[message],ExecutionAvailable=false}}:null};
    }
    public async Task<MovementInfo> CreateMovementAsync(PortalActor actor,CreateMovementRequest request,CancellationToken token=default)
    {
        await Authorize(actor,token);TradeRules.Request(request.RequestId);
        if(request.Kind is not ("merge" or "transfer")||request.Realm is null||request.Realm.Length>32||request.Kind=="merge"&&(request.Realm.Length>0||request.CharacterId is not null)||request.Kind=="transfer"&&(request.Realm.Length==0||request.CharacterId is null||request.CharacterId.Length>32))throw new DemoException("Érvénytelen átadási kérelem.");
        var invitation=SecurityProtector.RandomToken();var now=Now;
        var row=new MovementRow{Id=Guid.NewGuid().ToString("N"),Domain=actor.AuthDomainId,SourceId=actor.AccountId,SourceName=actor.Name,RequestId=request.RequestId,Kind=request.Kind,Realm=request.Realm,CharacterId=request.CharacterId,InvitationHash=Hash(invitation),InvitationCipher=protector().Protect(invitation),CreatedTicks=now.UtcTicks,UpdatedTicks=now.UtcTicks,ExpiresTicks=now.AddHours(24).UtcTicks};
        // Also checks current ownership and service policy before issuing an invitation.
        _=await gateway.Preview(row,token);
        return Project(actor,await store.Create(actor,row,now.UtcTicks,token));
    }
    public async Task<MovementInfo> JoinMovementAsync(PortalActor actor,JoinMovementRequest request,CancellationToken token=default)
    {
        await Authorize(actor,token);if(request.Invitation is null||request.Invitation.Length!=64||request.Invitation.Any(c=>!Uri.IsHexDigit(c)))throw MovementRules.Missing();
        return Project(actor,await store.Join(actor,Hash(request.Invitation),Now.UtcTicks,token));
    }
    private async Task<(MovementPlan Plan,string Source,string Target)> Preview(MovementRow row,DateTimeOffset expiry,CancellationToken token)
    {
        if(row.TargetId is null)throw new DemoException("Előbb a célaccountnak csatlakoznia kell.",409);
        var source=await Account(row.Domain,row.SourceId,token);var target=await Account(row.Domain,row.TargetId,token);
        var scope=await gateway.Preview(row,token);
        if(row.Kind=="merge"&&source.GmLevel>0)scope=scope with{Blockers=[..scope.Blockers,"GM-account összevonása külön üzemeltetői rendezést igényel."]};
        var hash=Hash(JsonSerializer.Serialize(new{row.Kind,row.Domain,row.SourceId,row.TargetId,scope,source=source.CredentialFingerprint,target=target.CredentialFingerprint,sourceEmail=source.Email,targetEmail=target.Email,sourceGm=source.GmLevel,targetGm=target.GmLevel,expiry}));
        return(new(row.Kind,row.SourceId,source.Name,row.TargetId,target.Name,scope,hash,expiry),source.CredentialFingerprint,target.CredentialFingerprint);
    }
    private static void Clear(MovementRow row){row.SourceApproval="";row.TargetApproval="";row.Status="review";}
    public async Task<MovementInfo> ActOnMovementAsync(PortalActor actor,MovementAction request,CancellationToken token=default)
    {
        await Authorize(actor,token);var row=await store.Find(actor,request.Id,token);
        if(request.Revision!=row.Revision)throw new DemoException("A kérelem megváltozott. Frissítsd az adatokat.",409);
        if(request.Action=="cancel")return Project(actor,await store.Change(actor,row.Id,row.Revision,"cancel",r=>{if(r.Status=="executing")throw new DemoException("A végrehajtás eredménye előbb ellenőrizendő.",409);Clear(r);r.Status="cancelled";},Now.UtcTicks,token));
        if(row.Status=="executing"){
            if(request.Action!="execute")throw new DemoException("A végrehajtás eredménye előbb ellenőrizendő.",409);
            return await Execute(actor,row,Plan(row)??throw new InvalidDataException("Missing execution plan."),token);
        }
        if(request.Action=="preview"){
            var next=await Preview(row,Now.AddMinutes(15),token);
            return Project(actor,await store.Change(actor,row.Id,row.Revision,"preview",r=>{Clear(r);r.PlanHash=next.Plan.Hash;r.PlanJson=JsonSerializer.Serialize(next.Plan);r.SourceFingerprint=next.Source;r.TargetFingerprint=next.Target;},Now.UtcTicks,token));
        }
        if(request.Action is not ("approve" or "execute"))throw new DemoException("Ismeretlen művelet.");
        var plan=Plan(row)??throw new DemoException("Előbb kérj előnézetet.",409);
        if(plan.ExpiresAt<=Now||request.PlanHash!=row.PlanHash||row.ExpiresTicks<=Now.UtcTicks)throw new DemoException("Az előnézet lejárt vagy megváltozott. Mindkét jóváhagyás újra szükséges.",409);
        var current=await Preview(row,plan.ExpiresAt,token);
        if(current.Plan.Hash!=row.PlanHash){
            _=await store.Change(actor,row.Id,row.Revision,"invalidate",r=>{Clear(r);r.PlanJson=null;r.PlanHash="";},Now.UtcTicks,token);
            throw new DemoException("Az adatok megváltoztak. Új előnézet és mindkét jóváhagyás szükséges.",409);
        }
        if(plan.Scope.Blockers.Length>0)throw new DemoException("Az előnézetben jelzett feltételeket előbb rendezni kell.",409);
        if(request.Action=="approve"){
            var fingerprint=await security.VerifySensitiveActionAsync(actor,request.Password,request.Code,token);
            if(fingerprint!=(actor.AccountId==row.SourceId?row.SourceFingerprint:row.TargetFingerprint))throw new DemoException("Az account adatai megváltoztak. Kérj új előnézetet.",409);
            return Project(actor,await store.Change(actor,row.Id,row.Revision,"approve",r=>{if(actor.AccountId==r.SourceId)r.SourceApproval=r.PlanHash;else r.TargetApproval=r.PlanHash;r.Status=r.SourceApproval==r.PlanHash&&r.TargetApproval==r.PlanHash?"approved":"review";},Now.UtcTicks,token));
        }
        if(row.SourceApproval!=row.PlanHash||row.TargetApproval!=row.PlanHash)throw new DemoException("Mindkét account külön jóváhagyása szükséges.",409);
        if(!plan.Scope.ExecutionAvailable)throw new DemoException("A jóváhagyások rögzítve; a végrehajtás ezen a szerveren még nem elérhető.",409);
        row=await store.Change(actor,row.Id,row.Revision,"begin",r=>r.Status="executing",Now.UtcTicks,token);
        return await Execute(actor,row,plan,token);
    }
    private async Task<MovementInfo> Execute(PortalActor actor,MovementRow row,MovementPlan plan,CancellationToken token)
    {
        if(!plan.Scope.Synthetic||!plan.Scope.ExecutionAvailable)throw new DemoException("A natív végrehajtás még nem elérhető.",409);
        await gateway.Execute(row,plan,token);
        return Project(actor,await store.Change(actor,row.Id,row.Revision,"complete",r=>r.Status="completed",Now.UtcTicks,CancellationToken.None));
    }
}
