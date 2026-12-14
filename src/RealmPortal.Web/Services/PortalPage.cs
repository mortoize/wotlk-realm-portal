using Microsoft.AspNetCore.Components;
namespace RealmPortal.Web.Services;

public abstract class PortalPage : ComponentBase, IAsyncDisposable
{
    [Inject] protected PortalSession Session { get; set; } = default!;
    protected override void OnInitialized() { Session.Changed += Refresh; }
    private async void Refresh() { try { await InvokeAsync(StateHasChanged); } catch (Exception e) { await DispatchExceptionAsync(e); } }
    public virtual ValueTask DisposeAsync() { Session.Changed -= Refresh; return ValueTask.CompletedTask; }
}
