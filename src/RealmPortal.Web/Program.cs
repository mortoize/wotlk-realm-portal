using System.Security.Claims;
using Microsoft.AspNetCore.Localization;
using System.Globalization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.DataProtection;
using RealmPortal.Contracts;
using RealmPortal.Dummy;
using RealmPortal.Web.Components;
using RealmPortal.Web.Services;
if (args.Length == 2 && args[0] == "--healthcheck") { using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(4) }; try { return (await http.GetAsync(args[1])).IsSuccessStatusCode ? 0 : 1; } catch (HttpRequestException) { return 1; } catch (TaskCanceledException) { return 1; } }
var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseStaticWebAssets();
if (!builder.Configuration.GetValue("Skeleton:Enabled", true)) throw new InvalidOperationException("Only the dummy UI skeleton is implemented.");
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddAuthentication("PortalSession").AddPolicyScheme("PortalSession", null, o => o.ForwardDefaultSelector = c => c.Request.Cookies.ContainsKey("rp.admin") ? "PortalAdmin" : "PortalPlayer")
 .AddCookie("PortalPlayer", o => { o.Cookie.Name = "rp.player"; o.Cookie.HttpOnly = true; o.Cookie.SameSite = SameSiteMode.Strict; o.LoginPath = "/login"; o.AccessDeniedPath = "/denied"; o.ExpireTimeSpan = TimeSpan.FromHours(4); })
 .AddCookie("PortalAdmin", o => { o.Cookie.Name = "rp.admin"; o.Cookie.HttpOnly = true; o.Cookie.SameSite = SameSiteMode.Strict; o.LoginPath = "/admin/login"; o.AccessDeniedPath = "/denied"; o.ExpireTimeSpan = TimeSpan.FromMinutes(30); });
builder.Services.AddAuthorization(o => o.AddPolicy("PortalAdmin", p => p.AddAuthenticationSchemes("PortalAdmin").RequireAuthenticatedUser().RequireRole("Admin").RequireClaim("DemoMfa", "passed")));
var protection = builder.Services.AddDataProtection().SetApplicationName("RealmPortal.Skeleton"); if (builder.Configuration["DataProtectionPath"] is { } keyPath) protection.PersistKeysToFileSystem(new DirectoryInfo(keyPath));
if (builder.Configuration["Backend:Mode"] == "Http") builder.Services.AddHttpClient<IPortalBackend, HttpPortalBackend>(client => { client.BaseAddress = new Uri(builder.Configuration["Backend:BaseUrl"] ?? "http://localhost:17811/api/"); client.Timeout = TimeSpan.FromSeconds(12); });
else builder.Services.AddSingleton<IPortalBackend, DummyEngine>();
builder.Services.AddSingleton<LocalMedia>();
builder.Services.AddSingleton<TranslationCatalog>();
builder.Services.AddScoped<UiText>();
builder.Services.AddScoped<PortalSession>();
var app = builder.Build();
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
app.MapGet("/health", () => Results.Ok(new { status = "healthy", mode = "dummy-ui", nativeConnections = false })).AllowAnonymous();
app.MapPost("/auth/demo-login", async (HttpContext context, IAntiforgery antiforgery) =>
{
    try { await antiforgery.ValidateRequestAsync(context); } catch (AntiforgeryValidationException) { return Results.BadRequest("Invalid antiforgery token."); }
    var form = await context.Request.ReadFormAsync(); var admin = form["area"] == "admin"; var name = form["account"].ToString().Trim().ToUpperInvariant();
    if (form["code"] != "123456" || admin && name != "SERVERADMIN" || !admin && name is not ("TESTACCOUNT" or "FAMILYTEST")) return Results.LocalRedirect(admin ? "/admin/login?error=1" : "/login?error=1");
    await context.SignOutAsync("PortalPlayer"); await context.SignOutAsync("PortalAdmin"); var scheme = admin ? "PortalAdmin" : "PortalPlayer"; var claims = new List<Claim> { new(ClaimTypes.Name, name), new("AccountId", admin ? "9001" : name == "TESTACCOUNT" ? "101" : "102"), new("AuthDomainId", "family-auth") }; if (admin) { claims.Add(new(ClaimTypes.Role, "Admin")); claims.Add(new("DemoMfa", "passed")); }
    await context.SignInAsync(scheme, new ClaimsPrincipal(new ClaimsIdentity(claims, scheme))); return Results.LocalRedirect(admin ? "/admin" : "/account");
}).AllowAnonymous();
app.MapPost("/auth/logout", async (HttpContext context, IAntiforgery antiforgery) => { try { await antiforgery.ValidateRequestAsync(context); } catch (AntiforgeryValidationException) { return Results.BadRequest("Invalid antiforgery token."); } await context.SignOutAsync("PortalPlayer"); await context.SignOutAsync("PortalAdmin"); return Results.LocalRedirect("/"); });
app.MapGet("/media/status", (LocalMedia media) => Results.Ok(new { ready = media.Ready, profile = "3.3.5a" }));
app.MapMethods("/media/client/{**path}", ["GET", "HEAD"], (string? path, HttpRequest request, LocalMedia media) => { var file = media.Find(path); if (request.Query.ContainsKey("exists")) return file is null ? Results.NoContent() : (IResult)Results.Ok(); return file is null ? Results.NotFound() : (IResult)Results.File(file, "application/octet-stream", enableRangeProcessing: true); });
app.MapStaticAssets(); app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
await app.RunAsync(); return 0;
public partial class Program;
