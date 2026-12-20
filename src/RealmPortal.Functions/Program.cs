using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore;
using RealmPortal.Functions;
using RealmPortal.Native.Persistence;

if(args.Length==2&&args[0]=="--inspect-store-catalog"||args.Length==3&&args[0]=="--refresh-store-catalog")
{
    var config=new ConfigurationBuilder();if(Environment.GetEnvironmentVariable("PortalConfigPath") is {} file)config.AddJsonFile(file,optional:false);config.AddEnvironmentVariables();
    var configuration=config.Build();var native=configuration.GetSection("Native").Get<RealmPortal.Native.NativeOptions>()??throw new InvalidOperationException("Native configuration is required.");native.Validate();
    if(!int.TryParse(args[1],out var realmId))throw new InvalidOperationException("A numeric realm ID is required.");var realm=native.Realms.Single(x=>x.Id==realmId);
    async Task<MySqlConnector.MySqlConnection> Open(CancellationToken token){var c=new MySqlConnector.MySqlConnection(native.ConnectionString);try{await c.OpenAsync(token);return c;}catch{await c.DisposeAsync();throw;}}
    var sourceFingerprint=await RealmPortal.Native.Store.StoreSourceVersion.ReadAsync(Open,realm.WorldDatabase,native.DbcRoot,CancellationToken.None);
    var importer=new RealmPortal.Native.Store.StoreImporter(Open,realm.WorldDatabase,new(native.DbcRoot));var rows=await importer.ReadAsync(args[1],CancellationToken.None);
    var readOnly=args[0]=="--inspect-store-catalog";
    if(!readOnly){
        if(!int.TryParse(args[2],out var revision)||revision<0)throw new InvalidOperationException("An expected Store revision is required.");
        var data=configuration.GetSection("PortalData").Get<PortalDataOptions>()??throw new InvalidOperationException("Portal data configuration is required.");
        data.Validate(native);if(data.Provider!="MySql")throw new InvalidOperationException("Store refresh requires portal MySQL.");
        if(sourceFingerprint!=await RealmPortal.Native.Store.StoreSourceVersion.ReadAsync(Open,realm.WorldDatabase,native.DbcRoot,CancellationToken.None))throw new InvalidOperationException("Store source changed during import.");
        await new RealmPortal.Native.Persistence.MySqlStore(data).ReplaceAsync(args[1],revision,rows,"Operator",DateTimeOffset.UtcNow.UtcTicks,CancellationToken.None,sourceFingerprint);
    }
    Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(new{realmId,readOnly,sourceFingerprint,total=rows.Length,groups=rows.GroupBy(x=>new{x.Category,x.State}).Select(g=>new{g.Key.Category,g.Key.State,count=g.Count()}).OrderBy(x=>x.Category).ThenBy(x=>x.State)}));return 0;
}

if(args.Length==2&&args[0]=="--healthcheck"){using var http=new HttpClient{Timeout=TimeSpan.FromSeconds(4)};try{return(await http.GetAsync(args[1])).IsSuccessStatusCode?0:1;}catch(Exception e)when(e is HttpRequestException or TaskCanceledException){return 1;}}
var host=new HostBuilder().ConfigureAppConfiguration(config=>{if(Environment.GetEnvironmentVariable("PortalConfigPath") is {} path)config.AddJsonFile(path,optional:false,reloadOnChange:false);config.AddEnvironmentVariables();})
    .ConfigureFunctionsWorkerDefaults().ConfigureServices(services=>{services.AddSingleton<PortalEngineHost>();services.AddSingleton<PortalAddonHost>();services.AddSingleton<PortalCharacterLifecycleHost>();services.AddSingleton<PortalAccountMovementHost>();services.AddHostedService<PortalAddonWorker>();services.AddHostedService<PortalMailWorker>();services.AddHostedService<PortalServiceWorker>();services.AddHostedService<PortalStoreSourceWorker>();services.AddHostedService<PortalTradeWorker>();}).Build();
var portal=host.Services.GetRequiredService<PortalEngineHost>();
if(args.Length==1&&args[0]=="--setup-token"){Console.WriteLine(portal.Installation.IssueOwnerToken(DateTimeOffset.UtcNow));return 0;}
if(args.Length==2&&args[0]=="--recover-admin")
{
    await portal.Security.OperatorRecoveryAsync(args[1]);Console.WriteLine("TOTP reset. Sign in to the portal and enroll a new factor immediately.");return 0;
}
if(args.Length==1&&args[0]=="--migrate-portal")
{
    if(portal.Mode!="Native")throw new InvalidOperationException("Portal migrations require Native mode.");
    await using var db=new PortalDbContext(new DbContextOptionsBuilder<PortalDbContext>().UseMySql(portal.Data.ConnectionString,new MySqlServerVersion(Version.Parse(portal.Data.ServerVersion))).Options);await db.Database.MigrateAsync();return 0;
}
if(args.Length==1&&args[0]=="--refresh-addons")
{
    var catalog=host.Services.GetRequiredService<PortalAddonHost>();var refreshed=0;
    while(refreshed<100&&await catalog.Service.RefreshOneAsync(CancellationToken.None))refreshed++;
    Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(new{refreshed}));return 0;
}
await host.RunAsync();return 0;
