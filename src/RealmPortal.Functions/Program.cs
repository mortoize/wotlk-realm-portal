using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using RealmPortal.Dummy;
using Microsoft.Extensions.Configuration;
using RealmPortal.Contracts;
using RealmPortal.Native;
if (args.Length == 2 && args[0] == "--healthcheck") { using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(4) }; try { return (await http.GetAsync(args[1])).IsSuccessStatusCode ? 0 : 1; } catch (HttpRequestException) { return 1; } catch (TaskCanceledException) { return 1; } }
var host = new HostBuilder().ConfigureAppConfiguration(config => { if(Environment.GetEnvironmentVariable("PortalConfigPath") is {} path)config.AddJsonFile(path,optional:false,reloadOnChange:false);config.AddEnvironmentVariables(); })
    .ConfigureFunctionsWorkerDefaults().ConfigureServices((context,services) =>
    {
        var mode=context.Configuration["Portal:Mode"]??"Dummy";
        if(mode.Equals("Native",StringComparison.OrdinalIgnoreCase)){var options=new NativeOptions();context.Configuration.GetSection("Native").Bind(options);services.AddSingleton<IPortalBackend>(new NativeBackend(options));}
        else if(mode.Equals("Dummy",StringComparison.OrdinalIgnoreCase))services.AddSingleton<IPortalBackend,DummyEngine>();
        else throw new InvalidOperationException("Unknown portal backend mode.");
    }).Build();
await host.RunAsync();
return 0;
