using Microsoft.JSInterop;
namespace RealmPortal.Web.Services;

public sealed class EmailLinkInterop(IJSRuntime js):IAsyncDisposable
{
    private const string Module="./Components/Pages/AccountEmailPage.razor.js";
    private const string Read="readToken";
    private IJSObjectReference? module;
    public async ValueTask<string> ReadTokenAsync(){module??=await js.InvokeAsync<IJSObjectReference>("import",Module);return await module.InvokeAsync<string>(Read);}
    public async ValueTask DisposeAsync(){try{if(module is not null)await module.DisposeAsync();}catch(JSDisconnectedException){}}
}
