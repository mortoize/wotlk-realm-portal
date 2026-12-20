using System.Text.Json;
using Microsoft.Azure.Functions.Worker.Http;
using RealmPortal.Contracts;
using RealmPortal.Native;

namespace RealmPortal.Functions;

public sealed partial class PortalFunctions
{
    private async Task<HttpResponseData> PublicAddonRoute(HttpRequestData request, string path, CancellationToken token)
    {
        var q = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        if (path == "addons")
        {
            int Number(string name, int fallback) => q[name] is null ? fallback : int.TryParse(q[name], out var value) ? value : throw new DemoException("Érvénytelen addonkeresés.");
            return await Reply(request, await addons.Service.BrowseAsync(new(q["search"] ?? "", q["category"] ?? "all", q["channel"] ?? "all", Number("page", 1), Number("pageSize", 12)), token));
        }
        var parts = path.Split('/');
        if (parts.Length == 4 && parts[0] == "addons" && parts[1] == "download") return await Reply(request, await addons.Service.DownloadAsync(parts[2], parts[3], token));
        throw new DemoException("A letöltés nem található.", 404);
    }
    private async Task<HttpResponseData> AdminAddonRoute(HttpRequestData request, IPortalBackend engine, PortalActor actor, CancellationToken token)
    {
        if (!actor.IsAdmin) throw new DemoException("Adminjog szükséges.", 403);
        if (engine is NativeBackend native) await native.AuthorizeAddonAdministrationAsync(actor, token);
        if (request.Method == "GET") return await Reply(request, await addons.Service.AdministrationAsync(actor, token));
        var input = await JsonSerializer.DeserializeAsync<AddonAdminCommand>(request.Body, Json, token) ?? throw new DemoException("Érvénytelen addonkatalógus-művelet.");
        return await Reply(request, await addons.Service.ChangeAsync(actor, input, token));
    }
}
