using RealmPortal.Contracts;
namespace RealmPortal.Web.Services;

public static class AddonDownloads
{
    public static void MapAddonDownloads(this WebApplication app) => app.MapGet("/addons/download/{id}/{channel}", async (string id, string channel, IPortalAddons addons, HttpContext context) =>
    {
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers["Referrer-Policy"] = "no-referrer";
        try
        {
            var result = await addons.GetAddonDownloadAsync(id, channel, context.RequestAborted);
            if (!Uri.TryCreate(result.Url, UriKind.Absolute, out var url) || url.Scheme != "https" || url.Host != "github.com" || !url.IsDefaultPort || url.UserInfo.Length > 0 || url.Query.Length > 0 || url.Fragment.Length > 0) return Results.LocalRedirect("/addons?download=unavailable");
            return Results.Redirect(result.Url);
        }
        catch (Exception e) when (e is DemoException or HttpRequestException or TaskCanceledException)
        { return Results.LocalRedirect("/addons?download=" + (e is DemoException { StatusCode: 409 } ? "busy" : "unavailable")); }
    }).AllowAnonymous().RequireRateLimiting("portal-auth");
}
