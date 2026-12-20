using System.Text.Json;
using Microsoft.Azure.Functions.Worker.Http;
using RealmPortal.Contracts;

namespace RealmPortal.Functions;

public sealed partial class PortalFunctions
{
    private async Task<HttpResponseData> AccountMovementRoute(HttpRequestData request,string path,PortalActor actor,CancellationToken token)
    {
        var service=movements.Service;var q=System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        async Task<T> Body<T>(){
            using var buffer=new MemoryStream();var bytes=new byte[4096];int read;
            while((read=await request.Body.ReadAsync(bytes,token))>0){if(buffer.Length+read>20_000)throw new DemoException("A kérés túl nagy.",413);buffer.Write(bytes,0,read);}
            buffer.Position=0;return await JsonSerializer.DeserializeAsync<T>(buffer,Json,token)??throw new DemoException("Érvénytelen kérés.");
        }
        if(request.Method=="GET"){
            if(path=="account-movements/detail")return await Reply(request,await service.GetMovementAsync(actor,q["id"]??"",token));
            if(path=="account-movements"){
                var page=q["page"]is null?1:int.TryParse(q["page"],out var p)?p:throw new DemoException("Érvénytelen oldalszám.");
                return await Reply(request,await service.GetMovementsAsync(actor,page,token));
            }
        }
        if(request.Method=="POST"){
            if(path=="account-movements/create")return await Reply(request,await service.CreateMovementAsync(actor,await Body<CreateMovementRequest>(),token));
            if(path=="account-movements/join")return await Reply(request,await service.JoinMovementAsync(actor,await Body<JoinMovementRequest>(),token));
            if(path=="account-movements/actions")return await Reply(request,await service.ActOnMovementAsync(actor,await Body<MovementAction>(),token));
        }
        throw new DemoException("A művelet nem található.",404);
    }
}
