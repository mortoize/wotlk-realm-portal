using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore;
using RealmPortal.Functions;
using RealmPortal.Native.Persistence;

if(args.Length==2&&args[0]=="--healthcheck"){using var http=new HttpClient{Timeout=TimeSpan.FromSeconds(4)};try{return(await http.GetAsync(args[1])).IsSuccessStatusCode?0:1;}catch(Exception e)when(e is HttpRequestException or TaskCanceledException){return 1;}}
var host=new HostBuilder().ConfigureAppConfiguration(config=>{if(Environment.GetEnvironmentVariable("PortalConfigPath") is {} path)config.AddJsonFile(path,optional:false,reloadOnChange:false);config.AddEnvironmentVariables();})
    .ConfigureFunctionsWorkerDefaults().ConfigureServices(services=>{services.AddSingleton<PortalEngineHost>();services.AddHostedService<PortalMailWorker>();}).Build();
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
await host.RunAsync();return 0;
