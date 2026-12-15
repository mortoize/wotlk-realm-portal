using RealmPortal.Contracts;
namespace RealmPortal.Web.Services;

public sealed class PortalRuntimeState(IPortalBackend backend,IConfiguration configuration,ILogger<PortalRuntimeState> logger)
{
    private Task? loading;
    public PortalRuntime? Runtime { get; private set; }
    public bool IsNative=>Runtime?.Mode.Equals("native",StringComparison.OrdinalIgnoreCase)==true||configuration.GetValue("Portal:Native",false);
    public string Title=>Runtime?.PortalTitle??configuration["Portal:Title"]??"RealmPortal";
    public bool Error { get; private set; }
    public void Apply(PortalRuntime runtime){Runtime=runtime;Error=false;}
    public Task LoadAsync()=>loading??=Load();
    private async Task Load()
    {
        try{Runtime=await backend.GetRuntimeAsync();}
        catch(Exception e)when(e is HttpRequestException or TaskCanceledException or DemoException){logger.LogWarning(e,"Portal runtime unavailable");Error=true;}
    }
}
