using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RealmPortal.Contracts;
using RealmPortal.Native;
namespace RealmPortal.Functions;

public sealed class PortalStoreSourceWorker(PortalEngineHost host,ILogger<PortalStoreSourceWorker> logger):BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while(!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if(host.Mode=="Native"&&await host.GetEngineAsync(stoppingToken) is NativeBackend native)
                    await native.ReconcileStoreSourcesAsync(stoppingToken);
            }
            catch(OperationCanceledException)when(stoppingToken.IsCancellationRequested){break;}
            catch(Exception e)when(e is OperationCanceledException or MySqlConnector.MySqlException or Microsoft.EntityFrameworkCore.DbUpdateException or InvalidOperationException or
                DemoException or HttpRequestException or System.Text.Json.JsonException or IOException)
            {logger.LogWarning("Store source reconciliation is waiting for its configured data ({ErrorType}).",e.GetType().Name);}
            try{await Task.Delay(TimeSpan.FromMinutes(1),stoppingToken);}
            catch(OperationCanceledException)when(stoppingToken.IsCancellationRequested){break;}
        }
    }
}
