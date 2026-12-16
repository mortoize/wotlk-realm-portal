using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RealmPortal.Contracts;
using RealmPortal.Native;
namespace RealmPortal.Functions;

/// <summary>Reads existing native receipts; never submits or retries a game mutation.</summary>
public sealed class PortalServiceWorker(PortalEngineHost host,ILogger<PortalServiceWorker> logger):BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while(!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if(host.Mode=="Native"&&await host.GetEngineAsync(stoppingToken) is NativeBackend native)
                    await native.ReconcileServicesAsync(stoppingToken);
            }
            catch(OperationCanceledException)when(stoppingToken.IsCancellationRequested){break;}
            catch(Exception e)when(e is MySqlConnector.MySqlException or Microsoft.EntityFrameworkCore.DbUpdateException or InvalidOperationException or
                DemoException or HttpRequestException or System.Text.Json.JsonException or InvalidDataException)
            {logger.LogWarning("Service receipt reconciliation is waiting for the configured backend ({ErrorType}).",e.GetType().Name);}
            try{await Task.Delay(TimeSpan.FromSeconds(15),stoppingToken);}
            catch(OperationCanceledException)when(stoppingToken.IsCancellationRequested){break;}
        }
    }
}
