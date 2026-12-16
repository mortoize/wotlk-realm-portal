using RealmPortal.Contracts;
using RealmPortal.Native.Persistence;

namespace RealmPortal.Native;

public sealed record ServicePreview(QuoteInfo Quote,string Context,int SettingsRevision,string TargetKey);
public sealed record ServiceOutcome(string Status,string Message,string? OperationId=null,bool? CanCancel=null);
public interface IPlayerServiceGateway
{
    Task<ServicePreview> PreviewAsync(PortalActor actor,QuoteRequest request,CancellationToken token);
    Task<ServiceOutcome> DispatchAsync(PortalActor actor,PortalServiceOrderRow order,QuoteInfo quote,string context,CancellationToken token);
    Task<ServiceOutcome> InspectAsync(PortalActor actor,PortalServiceOrderRow order,QuoteInfo quote,string context,bool cancel,CancellationToken token);
    Task<ServiceOutcome?> ReconcileAsync(PortalServiceOrderRow order,QuoteInfo quote,string context,CancellationToken token)=>Task.FromResult<ServiceOutcome?>(null);
}

/// <summary>No game mutation is retried merely because the HTTP response was lost.</summary>
public sealed class PlayerServices(MySqlServiceOrders repository,IPlayerServiceGateway gateway,TimeProvider time)
{
    private string? reconcileCursor;
    public async Task ReconcileAsync(CancellationToken token)
    {
        var rows=await repository.PendingAsync(reconcileCursor,time.GetUtcNow().UtcTicks,token);
        if(rows.Length==0){reconcileCursor=null;return;}
        foreach(var row in rows)
        {
            token.ThrowIfCancellationRequested();reconcileCursor=row.Id;
            var lease=await repository.ClaimAsync(row.Id,time.GetUtcNow().UtcTicks,token);if(lease is null)continue;
            try
            {
                var stored=await repository.StoredQuoteAsync(row,token);
                using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(TimeSpan.FromSeconds(8));
                var outcome=await gateway.ReconcileAsync(row,MySqlServiceOrders.Quote(stored),stored.Context,timeout.Token);
                if(outcome is not null)await repository.UpdateAsync(row.Id,outcome,"Portal reconciler","",time.GetUtcNow().UtcTicks,token);
            }
            catch(Exception e)when(e is HttpRequestException or OperationCanceledException or DemoException or System.Text.Json.JsonException or InvalidDataException or MySqlConnector.MySqlException)
            {token.ThrowIfCancellationRequested();/* Unknown is not unused; retain the durable hold and retry reads later. */}
            finally{await repository.ReleaseAsync(row.Id,lease,CancellationToken.None);}
        }
    }
    public static readonly string[] Supported=["rename","customize","race","faction","ff","dm","pb","store","store-set","profession","recipes"];
    public static string Name(string kind)=>kind switch{"rename"=>"Névváltoztatás","customize"=>"Kinézet megváltoztatása","race"=>"Race Change","faction"=>"Faction Change","ff"=>"Karakter LVLUP · FastForward","dm"=>"Dungeon Master hozzáférés","pb"=>"Playerbots hozzáférés","profession"=>"Profession boost","recipes"=>"Hiányzó recipe csomag",_=>kind};
    public Task<OrderInfo[]> ListAsync(PortalActor actor,string[]? adminRealms,CancellationToken token)=>repository.ListAsync(actor,adminRealms,token);
    public Task<bool> ActiveCharacterAsync(string realm,string character,CancellationToken token)=>repository.ActiveCharacterAsync(realm,character,token);
    public async Task<QuoteInfo> QuoteAsync(PortalActor actor,QuoteRequest request,CancellationToken token)
    {
        var preview=await gateway.PreviewAsync(actor,request,token);
        var quote=preview.Quote with{Id="q"+Guid.NewGuid().ToString("N")[1..],ExpiresAt=time.GetUtcNow().AddMinutes(5)};
        await repository.SaveQuoteAsync(actor,quote,preview.Context,preview.SettingsRevision,token);return quote;
    }
    public async Task<string> ExecuteAsync(PortalActor actor,CommandRequest command,CancellationToken token)
    {
        NativeAdminCommands.RequestKey(command.RequestId);
        if(command.Operation is not (DemoOperation.ConfirmQuote or DemoOperation.RefreshServiceOrder or DemoOperation.CancelServiceOrder))throw new DemoException("Érvénytelen szolgáltatásművelet.");
        if(command.Operation==DemoOperation.ConfirmQuote)
        {
            var hash=NativeRequestFingerprint.Hash(command);
            if(await repository.FindRequestAsync(actor,command.RequestId,token) is {} prior){MySqlServiceOrders.Check(prior,hash);return prior.Message;}
            var stored=await repository.GetQuoteAsync(actor,command.QuoteId??"",token);var quote=MySqlServiceOrders.Quote(stored);
            var current=await gateway.PreviewAsync(actor,quote.Request,token);
            if(current.Quote.Revision!=quote.Revision||current.Quote.Target!=quote.Target||current.Quote.Price!=quote.Price||current.Context!=stored.Context||current.SettingsRevision!=stored.SettingsRevision)throw new DemoException("A cél vagy a csomag megváltozott. Kérj új ajánlatot.",409);
            var reserved=await repository.ReserveAsync(actor,command,stored,current.TargetKey,time.GetUtcNow().UtcTicks,token);
            if(!reserved.New)return reserved.Order.Message;
            // A cancellation or crash before this durable transition cannot dispatch later.
            if(!await repository.BeginDispatchAsync(reserved.Order.Id,time.GetUtcNow().UtcTicks,token))return (await repository.FindAsync(reserved.Order.Id,token)).Message;
            ServiceOutcome outcome;
            try{outcome=await gateway.DispatchAsync(actor,reserved.Order,quote,stored.Context,token);}
            catch(Exception e)when(e is HttpRequestException or OperationCanceledException or DemoException or System.Text.Json.JsonException or InvalidDataException or MySqlConnector.MySqlException)
            {outcome=new("unknown","A művelet eredménye ellenőrzést igényel. A SHARD-foglalás megmaradt.");}
            return (await repository.UpdateAsync(reserved.Order.Id,outcome,actor.Name,"",time.GetUtcNow().UtcTicks,CancellationToken.None)).Message;
        }
        var order=await repository.FindAsync(command.Value??"",token);
        if(order.ActorKey!=MySqlServiceOrders.ActorKey(actor))throw new DemoException("A rendelés nem található.",404);
        if(MySqlServiceOrders.Terminal(order.Status))return order.Message;
        ServiceOutcome next;
        if(order.Status=="held")
        {
            next=command.Operation==DemoOperation.CancelServiceOrder?new("cancelled","A rendelés törölve; a SHARD-foglalás felszabadult.","local-reservation"):new("held",order.Message);
        }
        else
        {
            var stored=await repository.GetQuoteAsync(actor,order.QuoteId,token);
            try{next=await gateway.InspectAsync(actor,order,MySqlServiceOrders.Quote(stored),stored.Context,command.Operation==DemoOperation.CancelServiceOrder,token);}
            catch(Exception e)when(e is HttpRequestException or OperationCanceledException or DemoException or System.Text.Json.JsonException or InvalidDataException or MySqlConnector.MySqlException)
            {next=new("unknown","Az állapot most nem ellenőrizhető. A SHARD-foglalás megmaradt.");}
        }
        return (await repository.UpdateAsync(order.Id,next,actor.Name,"",time.GetUtcNow().UtcTicks,CancellationToken.None)).Message;
    }
    // Called only after NativeBackend has checked current GM authority for this exact realm.
    public async Task<string> SettleAsync(PortalActor actor,CommandRequest command,string[] allowedRealms,CancellationToken token)
    {
        if(!actor.IsAdmin||command.Amount is not ("completed" or "failed")||(command.Reason?.Length??0)>500)throw new DemoException("Érvénytelen admin lezárás.",403);
        var order=await repository.FindAsync(command.Value??"",token);if(!allowedRealms.Contains(order.RealmId))throw new DemoException("Ehhez a realmhez nincs adminjog.",403);
        return (await repository.UpdateAsync(order.Id,new(command.Amount,"Admin által egyeztetett rendelés. "+(command.Amount=="completed"?"A SHARD levonva.":"A SHARD-foglalás felszabadult.")),actor.Name,command.Reason?.Trim()??"",time.GetUtcNow().UtcTicks,token,manual:true)).Message;
    }
}
