using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using RealmPortal.Contracts;
using RealmPortal.Native.Persistence;
using RealmPortal.Native.Professions;
namespace RealmPortal.Native;

public sealed partial class NativeBackend
{
    private string? adminProfessionCursor;
    private sealed record AdminProfessionContext(ProfessionContext Execution,string? JobId=null);
    private static string AdminProfessionMessage(string status)=>status switch
    {
        "completed"=>"A profession szolgáltatás teljesült.",
        "no_changes"=>"Nem volt alkalmazandó változás.",
        "failed" or "cancelled"=>"A profession szolgáltatás nem teljesült.",
        "queued"=>"A profession szolgáltatás a következő normál játékosbelépésre vár.",
        _=>"A profession szolgáltatás teljesítése ellenőrzés alatt áll."
    };
    private static AdminProfessionContext AdminContext(NativeReceipt receipt)=>JsonSerializer.Deserialize<AdminProfessionContext>(receipt.Context??"",ProfessionContract.Json)??throw new InvalidDataException("Missing admin profession context.");
    private static PortalServiceOrderRow AdminOrder(NativeReceipt receipt,AdminProfessionContext context)=>new()
    {
        RealmId=receipt.RealmId,CharacterId=receipt.CharacterId,Kind=context.Execution.Operation=="boost"?"profession":"recipes",
        NativeRequestId=receipt.NativeJobId!,NativeOperationId=context.JobId,ActorId=receipt.ActorId
    };
    private async Task<CommandResult> ExecuteAdminProfession(PortalActor actor,CommandRequest request,AdminPreview preview,
        NativeRealm realm,CharacterInfo character,string key,string hash,CancellationToken token)
    {
        if(character.IsBot||character.PendingServiceFlags!=0)throw new DemoException("A karakter jelenlegi állapota nem engedi ezt a műveletet.",409);
        var context=new AdminProfessionContext(ReadProfessionContext(preview.Context));
        var nativeId="portal-prof-"+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(actor.AccountId+":"+request.RequestId)))[..40];
        var receipt=new NativeReceipt(actor.AccountId,request.RequestId,hash,preview.Quote.RealmId,character.Id,"AdminProfession",
            preview.Quote.Request.AdminAction?.Reason??"","unknown",AdminProfessionMessage("unknown"),time.GetUtcNow(),nativeId,JsonSerializer.Serialize(context,ProfessionContract.Json));
        var admitted=false;NativeReceipt? duplicate=null;
        await portalState.Update(doc=>
        {
            if(doc.Receipts.TryGetValue(key,out duplicate))
            {
                if(duplicate.Hash!=hash)throw new DemoException("Azonos kérésazonosítóhoz eltérő tartalom tartozik.",409);
                return;
            }
            doc.Receipts[key]=receipt;admitted=true;
            doc.Audit.Add(new(receipt.RealmId,new(actor.Name,"AdminProfession",receipt.Reason,receipt.Message,time.GetUtcNow())));
        },token);
        if(!admitted)return new(duplicate!.Message,await GetSnapshotAsync(actor,token));
        previews.TryRemove(preview.Quote.Id,out _);
        ServiceOutcome outcome;
        try{outcome=await DispatchProfession(realm,AdminOrder(receipt,context),preview.Context,token);}
        catch(Exception e)when(e is HttpRequestException or OperationCanceledException or DemoException or JsonException or InvalidDataException)
        {outcome=new("unknown",AdminProfessionMessage("unknown"));}
        await SaveAdminProfessionOutcome(key,receipt,outcome,actor.Name,CancellationToken.None);
        return new(AdminProfessionMessage(outcome.Status),await GetSnapshotAsync(actor,token));
    }
    private async Task<ServiceOutcome> InspectAdminProfession(NativeRealm realm,NativeReceipt receipt,bool cancel,CancellationToken token)
    {
        var context=AdminContext(receipt);
        return await InspectProfession(realm,AdminOrder(receipt,context),JsonSerializer.Serialize(context.Execution,ProfessionContract.Json),cancel,token);
    }
    private async Task SaveAdminProfessionOutcome(string key,NativeReceipt original,ServiceOutcome outcome,string actor,CancellationToken token)
    {
        var context=AdminContext(original);
        if(outcome.OperationId is {Length:>0})context=context with{JobId=outcome.OperationId};
        var encoded=JsonSerializer.Serialize(context,ProfessionContract.Json);var message=AdminProfessionMessage(outcome.Status);
        if(original.Status==outcome.Status&&original.Context==encoded)return;
        await portalState.Update(doc=>
        {
            if(!doc.Receipts.TryGetValue(key,out var current)||MySqlServiceOrders.Terminal(current.Status)||
               current.Status==outcome.Status&&current.Context==encoded)return;
            doc.Receipts[key]=current with{Status=outcome.Status,Message=message,Context=encoded,At=time.GetUtcNow()};
            doc.Audit.Add(new(current.RealmId,new(actor,"AdminProfession",current.Reason,message,time.GetUtcNow())));
        },token);
    }
    public async Task ReconcileServicesAsync(CancellationToken token=default)
    {
        if(playerServices is null||serviceOrders is null)return;
        await playerServices.ReconcileAsync(token);
        var pending=await serviceOrders.PendingAdminProfessionsAsync(adminProfessionCursor,token);
        if(pending.Length==0)adminProfessionCursor=null;
        foreach(var receipt in pending)
        {
            adminProfessionCursor=receipt.ActorId+":"+receipt.RequestId;
            var realm=Realm(receipt.RealmId);if(realm is null)continue;
            try
            {
                using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(TimeSpan.FromSeconds(8));
                var outcome=await InspectAdminProfession(realm,receipt,false,timeout.Token);
                await SaveAdminProfessionOutcome(receipt.ActorId+":"+receipt.RequestId,receipt,outcome,"Portal reconciler",token);
            }
            catch(Exception e)when(e is HttpRequestException or OperationCanceledException or DemoException or JsonException or InvalidDataException)
            {token.ThrowIfCancellationRequested();}
        }
    }
}
