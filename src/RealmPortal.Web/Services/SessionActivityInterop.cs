using Microsoft.JSInterop;
namespace RealmPortal.Web.Services;

public sealed class SessionActivityInterop(IJSRuntime js) : IAsyncDisposable
{
    private IJSObjectReference? module, activity;
    public async Task StartAsync()
    {
        module=await js.InvokeAsync<IJSObjectReference>("import","./Components/Shared/SessionHeartbeat.razor.js");
        activity=await module.InvokeAsync<IJSObjectReference>("start","/auth/session/refresh");
    }
    public async ValueTask DisposeAsync()
    {
        try
        {
            if(activity is not null){await activity.InvokeVoidAsync("dispose");await activity.DisposeAsync();}
            if(module is not null)await module.DisposeAsync();
        }
        catch(JSDisconnectedException){}
    }
}
