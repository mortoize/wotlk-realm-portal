using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using RealmPortal.Dummy;
if (args.Length == 2 && args[0] == "--healthcheck") { using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(4) }; try { return (await http.GetAsync(args[1])).IsSuccessStatusCode ? 0 : 1; } catch (HttpRequestException) { return 1; } catch (TaskCanceledException) { return 1; } }
var host = new HostBuilder().ConfigureFunctionsWorkerDefaults().ConfigureServices(services => services.AddSingleton<DummyEngine>()).Build();
await host.RunAsync();
return 0;
