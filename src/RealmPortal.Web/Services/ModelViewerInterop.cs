using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
namespace RealmPortal.Web.Services;

public sealed class ModelViewerInterop(IJSRuntime js) : IAsyncDisposable
{
    private IJSObjectReference? module;
    public async Task<string> MountAsync(ElementReference host, object options) { module ??= await js.InvokeAsync<IJSObjectReference>("import", "./Components/Armory/ModelPreview.razor.js"); return await module.InvokeAsync<string>("mount", host, options); }
    public async Task ControlAsync(ElementReference host, string action) { if (module is not null) await module.InvokeVoidAsync("control", host, action); }
    public async Task DisposeHostAsync(ElementReference host) { if (module is not null) await module.InvokeVoidAsync("dispose", host); }
    public async ValueTask DisposeAsync() { if (module is not null) await module.DisposeAsync(); }
}
