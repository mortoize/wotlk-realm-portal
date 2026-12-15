using Microsoft.JSInterop;
namespace RealmPortal.Web.Services;
public sealed class WelcomeClipboardInterop(IJSRuntime js):IAsyncDisposable
{
 private IJSObjectReference? module;
 public async ValueTask<bool> CopyAsync(string value){module??=await js.InvokeAsync<IJSObjectReference>("import","./Components/Shared/WelcomeScreen.razor.js");return await module.InvokeAsync<bool>("copy",value);}
 public async ValueTask DisposeAsync(){try{if(module is not null)await module.DisposeAsync();}catch(JSDisconnectedException){}}
}
