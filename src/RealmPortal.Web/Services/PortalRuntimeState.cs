using RealmPortal.Contracts;
namespace RealmPortal.Web.Services;

public sealed class PortalRuntimeState(IPortalBackend backend,IConfiguration configuration,ILogger<PortalRuntimeState> logger)
{
    private Task? loading;
    public PortalRuntime? Runtime { get; private set; }
    public bool IsNative=>Runtime?.NativeConnections??configuration.GetValue("Portal:Native",false);
    public string Title=>Runtime?.Realms.FirstOrDefault()?.Name??configuration["Portal:Title"]??"Lady Vajs’ir";
    public bool Error { get; private set; }
    public Task LoadAsync()=>loading??=Load();
    private async Task Load()
    {
        try{Runtime=await backend.GetRuntimeAsync();}
        catch(Exception e)when(e is HttpRequestException or TaskCanceledException or DemoException){logger.LogWarning(e,"Portal runtime unavailable");Error=true;}
    }
}
