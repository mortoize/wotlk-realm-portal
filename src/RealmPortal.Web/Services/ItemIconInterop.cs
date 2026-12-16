using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
namespace RealmPortal.Web.Services;

public sealed class ItemIconInterop(IJSRuntime js) : IAsyncDisposable
{
    private IJSObjectReference? module;
    public async Task LoadAsync(ElementReference image, int itemId, string category) { module ??= await js.InvokeAsync<IJSObjectReference>("import", "./Components/Armory/ItemIcon.razor.js"); await module.InvokeVoidAsync("load", image, itemId, category); }
    public async Task LoadPathAsync(ElementReference image,string path){module??=await js.InvokeAsync<IJSObjectReference>("import","./Components/Armory/ItemIcon.razor.js");await module.InvokeVoidAsync("loadPath",image,path);}
    public async Task ReleaseAsync(ElementReference image){if(module is not null)await module.InvokeVoidAsync("unload",image);}
    public async ValueTask DisposeAsync() { if (module is not null) await module.DisposeAsync(); }
}
