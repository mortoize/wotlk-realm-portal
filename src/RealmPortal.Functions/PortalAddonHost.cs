using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RealmPortal.Native.Addons;
using RealmPortal.Native.Persistence;

namespace RealmPortal.Functions;

public sealed class PortalAddonHost
{
    public AddonCatalogService Service { get; }
    public bool BackgroundRefresh { get; }
    public PortalAddonHost(PortalEngineHost portal, IConfiguration configuration)
    {
        var options = configuration.GetSection("Addons").Get<AddonCatalogOptions>() ?? new();
        BackgroundRefresh = options.BackgroundRefresh ?? portal.Mode == "Native";
        IAddonCatalogStore store = portal.Mode == "Native"
            ? new MySqlAddonCatalogStore(() => { portal.Data.Validate(portal.Native); return portal.Data; }, portal.Native.Realms.FirstOrDefault()?.Id.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "")
            : new MemoryAddonCatalogStore();
        var client = new GitHubAddonClient(new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(25) }, options);
        Service = new(store, client, options, TimeProvider.System);
    }
}

public sealed class PortalAddonWorker(PortalAddonHost host, ILogger<PortalAddonWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var worked = false;
            try { if (host.BackgroundRefresh) worked = await host.Service.RefreshOneAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception e) when (e is MySqlConnector.MySqlException or Microsoft.EntityFrameworkCore.DbUpdateException or InvalidOperationException or InvalidDataException or RealmPortal.Contracts.DemoException)
            { logger.LogWarning("Addon refresh is waiting for its own database/configuration ({ErrorType}).", e.GetType().Name); }
            try { await Task.Delay(TimeSpan.FromSeconds(worked ? 2 : 30), stoppingToken); } catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }
}
