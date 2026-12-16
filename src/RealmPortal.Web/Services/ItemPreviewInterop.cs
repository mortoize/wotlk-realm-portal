using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using RealmPortal.Web.Components.Commerce;

namespace RealmPortal.Web.Services;

public sealed class ItemPreviewInterop(IJSRuntime js) : IAsyncDisposable
{
    private IJSObjectReference? module, handle;
    private string? elementId;
    private readonly SemaphoreSlim gate = new(1, 1);
    public async ValueTask ShowAsync(ElementReference anchor, ElementReference tooltip, DotNetObjectReference<StoreItemLink> owner)
    {
        await gate.WaitAsync();
        try
        {
            module ??= await js.InvokeAsync<IJSObjectReference>("import", "./Components/Commerce/StoreItemLink.razor.js");
            if (handle is not null && elementId != tooltip.Id) await HideCore();
            elementId = tooltip.Id;
            if (handle is null) handle = await module.InvokeAsync<IJSObjectReference>("show", anchor, tooltip, owner);
            else await handle.InvokeVoidAsync("position");
        }
        finally { gate.Release(); }
    }
    private async ValueTask HideCore()
    {
        var previous = handle; handle = null;
        if (previous is null) return;
        await previous.InvokeVoidAsync("dispose"); await previous.DisposeAsync();
    }
    public async ValueTask HideAsync()
    {
        await gate.WaitAsync();
        try { await HideCore(); }
        finally { gate.Release(); }
    }
    public async ValueTask DisposeAsync()
    {
        await gate.WaitAsync();
        try { await HideCore(); if (module is not null) await module.DisposeAsync(); }
        catch (JSDisconnectedException) { }
        finally { gate.Release(); }
    }
}
