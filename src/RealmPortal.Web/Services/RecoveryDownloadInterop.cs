using Microsoft.JSInterop;
namespace RealmPortal.Web.Services;

public sealed class RecoveryDownloadInterop(IJSRuntime js) : IAsyncDisposable
{
    private IJSObjectReference? module;
    public async Task DownloadAsync(string content)
    {
        module??=await js.InvokeAsync<IJSObjectReference>("import","./Components/Security/RecoveryCodesPanel.razor.js");
        await module.InvokeVoidAsync("download",content,"realmportal-recovery-codes.txt");
    }
    public async ValueTask DisposeAsync(){try{if(module is not null)await module.DisposeAsync();}catch(JSDisconnectedException){}}
}
