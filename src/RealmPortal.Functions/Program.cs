using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using RealmPortal.Dummy;
using Microsoft.Extensions.Configuration;
using RealmPortal.Contracts;
using RealmPortal.Native;
using RealmPortal.Native.Persistence;
if (args.Length == 2 && args[0] == "--healthcheck") { using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(4) }; try { return (await http.GetAsync(args[1])).IsSuccessStatusCode ? 0 : 1; } catch (HttpRequestException) { return 1; } catch (TaskCanceledException) { return 1; } }
var migrationOnly=args.Length==1&&args[0]=="--migrate-portal";
var host = new HostBuilder().ConfigureAppConfiguration(config => { if(Environment.GetEnvironmentVariable("PortalConfigPath") is {} path)config.AddJsonFile(path,optional:false,reloadOnChange:false);config.AddEnvironmentVariables(); })
    .ConfigureFunctionsWorkerDefaults().ConfigureServices((context,services) =>
    {
        var mode=context.Configuration["Portal:Mode"]??"Dummy";
        if(mode.Equals("Native",StringComparison.OrdinalIgnoreCase))
        {
            var options=new NativeOptions();context.Configuration.GetSection("Native").Bind(options);
            var data=new PortalDataOptions();context.Configuration.GetSection("PortalData").Bind(data);if(migrationOnly)data.ApplyMigrations=true;data.Validate(options);
            IPortalDocumentStore store=data.Provider=="MySql"?new MySqlPortalDocumentStore(options,data):new JsonPortalDocumentStore(options);
            var paymentOptions=new RealmPortal.Native.Payments.PaymentOptions();context.Configuration.GetSection("Payments").Bind(paymentOptions);
            services.AddSingleton(store);services.AddSingleton<IPortalBackend>(new NativeBackend(options,store:store,payments:data.Provider=="MySql"?new RealmPortal.Native.Payments.MySqlPaymentRepository(data):null,gateways:new RealmPortal.Native.Payments.PaymentGatewayFactory(new HttpClient(new SocketsHttpHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(40)}),paymentOptions:paymentOptions));
        }
        else if(mode.Equals("Dummy",StringComparison.OrdinalIgnoreCase))services.AddSingleton<IPortalBackend,DummyEngine>();
        else throw new InvalidOperationException("Unknown portal backend mode.");
    }).Build();
if(host.Services.GetService<IPortalDocumentStore>() is {} storage)await storage.InitializeAsync();
if(migrationOnly){if(host.Services.GetService<IPortalDocumentStore>() is null)throw new InvalidOperationException("Portal migrations require Native mode.");return 0;}
await host.RunAsync();
return 0;
