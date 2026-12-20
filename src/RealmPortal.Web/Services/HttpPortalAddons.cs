using RealmPortal.Contracts;
namespace RealmPortal.Web.Services;

public sealed partial class HttpPortalBackend
{
    public Task<AddonPage> GetAddonsAsync(AddonQuery q, CancellationToken token = default) => Send<AddonPage>("v1/addons?search=" + Uri.EscapeDataString(q.Search) + "&category=" + Uri.EscapeDataString(q.Category) + "&channel=" + Uri.EscapeDataString(q.Channel) + "&page=" + q.Page + "&pageSize=" + q.PageSize, token: token);
    public Task<AddonDownload> GetAddonDownloadAsync(string id, string channel, CancellationToken token = default) => Send<AddonDownload>("v1/addons/download/" + Uri.EscapeDataString(id) + "/" + Uri.EscapeDataString(channel), token: token);
    public Task<AddonAdministration> GetAddonAdministrationAsync(PortalActor actor, CancellationToken token = default) => Send<AddonAdministration>("v1/admin/addons", actor, token: token);
    public Task<AddonAdministration> ExecuteAddonAdministrationAsync(PortalActor actor, AddonAdminCommand command, CancellationToken token = default) => Send<AddonAdministration>("v1/admin/addons", actor, command, token);
}
