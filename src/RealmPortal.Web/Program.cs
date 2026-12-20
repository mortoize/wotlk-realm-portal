using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Localization;
using System.Globalization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.DataProtection;
using RealmPortal.Contracts;
using RealmPortal.Web.Components;
using RealmPortal.Web.Services;
if (args.Length == 2 && args[0] == "--healthcheck") { using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(4) }; try { return (await http.GetAsync(args[1])).IsSuccessStatusCode ? 0 : 1; } catch (HttpRequestException) { return 1; } catch (TaskCanceledException) { return 1; } }
var builder = WebApplication.CreateBuilder(args);
builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics",LogLevel.Warning);
if(Environment.GetEnvironmentVariable("PortalWebConfigPath") is {} portalConfig)builder.Configuration.AddJsonFile(portalConfig,optional:false,reloadOnChange:false).AddEnvironmentVariables();
builder.WebHost.UseStaticWebAssets();
builder.Services.AddScoped<PortalRuntimeState>();
builder.Services.AddScoped<PortalCookieEvents>();
builder.Services.Configure<ForwardedHeadersOptions>(o=>{o.ForwardedHeaders=ForwardedHeaders.XForwardedFor|ForwardedHeaders.XForwardedProto;if(builder.Configuration["Security:ReverseProxy"] is {} proxy)o.KnownProxies.Add(System.Net.IPAddress.Parse(proxy));});
builder.Services.AddRateLimiter(o=>{o.RejectionStatusCode=429;o.AddPolicy("portal-auth",context=>RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString()??"unknown",_=>new FixedWindowRateLimiterOptions{PermitLimit=60,Window=TimeSpan.FromMinutes(1),QueueLimit=0,AutoReplenishment=true}));});
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddCascadingAuthenticationState();
var sessionOptions=builder.Configuration.GetSection("Sessions").Get<PortalSessionOptions>()??new();sessionOptions.Validate();
builder.Services.AddSingleton(sessionOptions);
builder.Services.AddAuthentication("PortalSession").AddPolicyScheme("PortalSession", null, o => o.ForwardDefaultSelector = c => c.Request.Cookies.ContainsKey("rp.admin") ? "PortalAdmin" : "PortalPlayer")
 .AddCookie("PortalPlayer", o => { o.Cookie.Name = "rp.player"; o.Cookie.HttpOnly = true; o.Cookie.SecurePolicy=builder.Configuration.GetValue("Security:SecureCookies",false)?CookieSecurePolicy.Always:CookieSecurePolicy.SameAsRequest; o.EventsType=typeof(PortalCookieEvents); o.Cookie.SameSite = SameSiteMode.Strict; o.LoginPath = "/login"; o.AccessDeniedPath = "/account/security"; o.ExpireTimeSpan = sessionOptions.Idle(false); o.SlidingExpiration=true; })
 .AddCookie("PortalAdmin", o => { o.Cookie.Name = "rp.admin"; o.Cookie.HttpOnly = true; o.Cookie.SecurePolicy=builder.Configuration.GetValue("Security:SecureCookies",false)?CookieSecurePolicy.Always:CookieSecurePolicy.SameAsRequest; o.EventsType=typeof(PortalCookieEvents); o.Cookie.SameSite = SameSiteMode.Lax; o.LoginPath = "/admin/login"; o.AccessDeniedPath = "/admin/security"; o.ExpireTimeSpan = sessionOptions.Idle(true); o.SlidingExpiration=true; });
builder.Services.AddAuthorization(o => {
 o.DefaultPolicy=new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder().RequireAuthenticatedUser().RequireClaim("PortalScope","full").Build();
 o.AddPolicy("PortalAdmin",p=>p.AddAuthenticationSchemes("PortalAdmin").RequireAuthenticatedUser().RequireRole("Admin").RequireClaim("PortalAuth","verified").RequireClaim("PortalScope","full"));
 o.AddPolicy("PortalSecurity",p=>p.RequireAuthenticatedUser().RequireClaim("PortalAuth","verified"));
});
var protection = builder.Services.AddDataProtection().SetApplicationName("RealmPortal.Skeleton"); if (builder.Configuration["DataProtectionPath"] is { } keyPath) protection.PersistKeysToFileSystem(new DirectoryInfo(keyPath));
if (builder.Configuration["Backend:Mode"] != "Http") throw new InvalidOperationException("The Web requires the HTTP Functions backend. In-process dummy mode is not supported.");
var backendUrl = new Uri((builder.Configuration["Backend:BaseUrl"] ?? "http://localhost:17811/api/").TrimEnd('/') + "/", UriKind.Absolute);
if (backendUrl.Scheme is not ("http" or "https")) throw new InvalidOperationException("Backend:BaseUrl must be HTTP(S).");
builder.Services.AddHttpClient<IPortalBackend, HttpPortalBackend>(client => { client.BaseAddress = backendUrl; client.Timeout = TimeSpan.FromSeconds(60); }).RedactLoggedHeaders(_=>true);
builder.Services.AddScoped<IPortalAddons>(sp=>(IPortalAddons)sp.GetRequiredService<IPortalBackend>());
builder.Services.AddScoped<IPortalCharacterLifecycle>(sp=>(IPortalCharacterLifecycle)sp.GetRequiredService<IPortalBackend>());
builder.Services.AddScoped<IPortalAccountMovements>(sp=>(IPortalAccountMovements)sp.GetRequiredService<IPortalBackend>());
builder.Services.AddScoped<IPortalMigrationEvidence>(sp=>(IPortalMigrationEvidence)sp.GetRequiredService<IPortalBackend>());
builder.Services.AddScoped<IPortalTrade>(sp=>(IPortalTrade)sp.GetRequiredService<IPortalBackend>());
builder.Services.AddScoped<IPortalStoreEditor>(sp=>(IPortalStoreEditor)sp.GetRequiredService<IPortalBackend>());
builder.Services.AddScoped<IPortalStore>(sp=>(IPortalStore)sp.GetRequiredService<IPortalBackend>());
builder.Services.AddScoped<IPortalPayments>(sp=>(IPortalPayments)sp.GetRequiredService<IPortalBackend>());
builder.Services.AddScoped<IPortalSecurity>(sp=>(IPortalSecurity)sp.GetRequiredService<IPortalBackend>());
builder.Services.AddScoped<IPortalProfiles>(sp=>(IPortalProfiles)sp.GetRequiredService<IPortalBackend>());
builder.Services.AddSingleton<LocalMedia>();
builder.Services.AddSingleton<TranslationCatalog>();
builder.Services.AddScoped<UiText>();
builder.Services.AddScoped<ItemPreviewCache>();
builder.Services.AddScoped<PortalSession>();
var app = builder.Build();
app.UseForwardedHeaders();
app.UseRouting();
app.Use(async(context,next)=>{if(context.Request.Path.StartsWithSegments("/account/profile")||context.Request.Path.StartsWithSegments("/admin/profile")||context.Request.Path.StartsWithSegments("/account/security")||context.Request.Path.StartsWithSegments("/admin/security")||context.Request.Path.StartsWithSegments("/admin/mail")||context.Request.Path.StartsWithSegments("/account/email")||context.Request.Path.StartsWithSegments("/setup")||context.Request.Path.StartsWithSegments("/mail/oauth")){context.Response.Headers.CacheControl="no-store";context.Response.Headers["Referrer-Policy"]="no-referrer";context.Response.Headers["X-Robots-Tag"]="noindex, nofollow";}await next();});
app.UseRateLimiter();
var catalog = app.Services.GetRequiredService<TranslationCatalog>();
app.UseRequestLocalization(new RequestLocalizationOptions { DefaultRequestCulture = new RequestCulture("hu-HU"), SupportedCultures = catalog.Languages.Values.Select(l => CultureInfo.GetCultureInfo(l.Culture)).ToArray(), SupportedUICultures = catalog.Languages.Values.Select(l => CultureInfo.GetCultureInfo(l.Culture)).ToArray(), RequestCultureProviders = [new CookieRequestCultureProvider { CookieName = "rp.language" }] });
if (!app.Environment.IsDevelopment()) app.UseExceptionHandler("/Error", createScopeForErrors: true);
app.UseAuthentication(); app.UseAuthorization(); app.UseAntiforgery();
app.MapPost("/culture", async (HttpContext context, IAntiforgery antiforgery) =>
{
    try { await antiforgery.ValidateRequestAsync(context); } catch (AntiforgeryValidationException) { return Results.BadRequest("Invalid antiforgery token."); }
    var form = await context.Request.ReadFormAsync(); if (!catalog.Languages.TryGetValue(form["language"].ToString(), out var language)) return Results.BadRequest("Unsupported language.");
    context.Response.Cookies.Append("rp.language", CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(language.Culture)), new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Lax, IsEssential = true, Expires = DateTimeOffset.UtcNow.AddYears(1) });
    var target = form["returnUrl"].ToString(); return Results.LocalRedirect(!string.IsNullOrEmpty(target) && target.StartsWith('/') && !target.StartsWith("//") && !target.StartsWith("/\\") ? target : "/");
}).AllowAnonymous();
app.MapGet("/health", () => Results.Ok(app.Configuration.GetValue("Portal:Native",false) ? (object)new { status = "healthy", mode = "native-ui", check = "liveness" } : new { status = "healthy", mode = "dummy-ui", nativeConnections = false })).AllowAnonymous();
app.MapGet("/health/ready", async (IPortalBackend backend, HttpContext context) =>
{
    try { var status = await backend.GetStatusAsync(context.RequestAborted); return Results.Ok(new { status = "ready", backend = status.Service, mode = status.Mode, nativeConnections = status.NativeConnections }); }
    catch (Exception e) when (e is HttpRequestException or TaskCanceledException or DemoException) { return Results.Json(new { status = "unavailable", backend = "Functions" }, statusCode: 503); }
}).AllowAnonymous();
app.MapGet("/setup/access-example.sql",()=>Results.File(Path.Combine(AppContext.BaseDirectory,"Docs","portal-security-grants.example.sql"),"text/plain; charset=utf-8",fileDownloadName:"portal-security-grants.example.sql")).AllowAnonymous();
app.MapAddonDownloads();
app.MapPortalAuthentication();
app.MapMailOAuth();
app.MapPaymentWebhooks();
app.MapGet("/media/status", (LocalMedia media) => Results.Ok(new { ready = media.Ready, profile = "3.3.5a" }));
app.MapMethods("/media/client/{**path}", ["GET", "HEAD"], (string? path, HttpRequest request, LocalMedia media) => { var file = media.Find(path); if (request.Query.ContainsKey("exists")) return file is null ? Results.NoContent() : (IResult)Results.Ok(); return file is null ? Results.NotFound() : (IResult)Results.File(file, "application/octet-stream", enableRangeProcessing: true); });
app.MapStaticAssets(); app.MapGet("/auth/session/refresh",(HttpContext context)=>{context.Response.Headers.CacheControl="no-store";return Results.NoContent();}).RequireAuthorization();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
await app.RunAsync(); return 0;
public partial class Program;
