using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using RealmPortal.Contracts;
using RealmPortal.Web.Services;

namespace RealmPortal.Web.Components.Commerce;

public partial class StoreItemLink
{
    [Parameter, EditorRequired] public StoreProduct Product { get; set; } = null!;
    [Parameter] public string RealmId { get; set; } = "";
    private string Key => RealmId + "-" + Product.ItemId;
    private readonly string tipId = "store-item-" + Guid.NewGuid().ToString("N");
    private readonly CancellationTokenSource lifetime = new();
    private CancellationTokenSource? close;
    private ElementReference anchor, tooltip;
    private ItemInfo? item;
    private bool open, failed, hovered, focused;
    private string loadedKey = "";
    private ItemPreviewInterop? interop;
    private DotNetObjectReference<StoreItemLink>? reference;

    private void KeepOpen() => close?.Cancel();
    private Task Enter() { hovered = true; return Open(); }
    private Task Focus() { focused = true; return Open(); }
    private void HoverTooltip() { hovered = true; KeepOpen(); }
    private Task Blur() { focused = false; return ScheduleClose(); }
    private Task HandleKey(Microsoft.AspNetCore.Components.Web.KeyboardEventArgs args) => args.Key == "Escape" ? Dismiss() : Task.CompletedTask;
    protected override void OnParametersSet()
    {
        if (loadedKey.Length > 0 && loadedKey != Key) { open = false; item = null; loadedKey = ""; }
    }
    private async Task Open()
    {
        KeepOpen();
        if (open) return;
        open = true; failed = false;
        var key = Key;
        if (loadedKey == key && item is not null) return;
        item = null;
        try
        {
            var result = await Previews.GetAsync(key, lifetime.Token);
            if (key != Key || lifetime.IsCancellationRequested) return;
            item = result; loadedKey = key; failed = result is null;
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or DemoException) { failed = true; }
    }
    private async Task Leave()
    { hovered = false; await ScheduleClose(); }
    private async Task ScheduleClose()
    {
        KeepOpen();
        if (hovered || focused) return;
        using var delay = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        close = delay;
        try { await Task.Delay(150, delay.Token); if (!hovered && !focused) open = false; }
        catch (OperationCanceledException) when (delay.IsCancellationRequested) { }
        finally { if (ReferenceEquals(close, delay)) close = null; }
    }
    [JSInvokable] public Task Dismiss() { KeepOpen(); open = false; return InvokeAsync(StateHasChanged); }
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (open)
        {
            interop ??= new(JS); reference ??= DotNetObjectReference.Create(this);
            await interop.ShowAsync(anchor, tooltip, reference);
        }
        else if (interop is not null) await interop.HideAsync();
    }
    public async ValueTask DisposeAsync()
    {
        lifetime.Cancel(); close?.Cancel();
        if (interop is not null) await interop.DisposeAsync();
        reference?.Dispose(); lifetime.Dispose();
    }
}
