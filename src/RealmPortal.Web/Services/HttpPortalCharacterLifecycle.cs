using RealmPortal.Contracts;
namespace RealmPortal.Web.Services;

public sealed partial class HttpPortalBackend
{
    public Task<LifecycleOptions> GetLifecycleOptionsAsync(PortalActor actor, string realm, CancellationToken token = default) => Send<LifecycleOptions>("v1/lifecycle/options?realm=" + Uri.EscapeDataString(realm), actor, token: token);
    public Task<LifecyclePolicy> SaveLifecyclePolicyAsync(PortalActor actor, LifecyclePolicyUpdate request, CancellationToken token = default) => Send<LifecyclePolicy>("v1/admin/lifecycle/policy", actor, request, token);
    public Task<MigrationRequestInfo> CreateMigrationDraftAsync(PortalActor actor, MigrationDraftRequest request, CancellationToken token = default) => Send<MigrationRequestInfo>("v1/lifecycle/drafts", actor, request, token);
    public Task<MigrationRequestPage> GetMigrationRequestsAsync(PortalActor actor, MigrationQuery query, bool admin = false, CancellationToken token = default) => Send<MigrationRequestPage>("v1/" + (admin ? "admin/" : "") + "lifecycle/requests?realm=" + Uri.EscapeDataString(query.Realm) + "&search=" + Uri.EscapeDataString(query.Search) + "&status=" + Uri.EscapeDataString(query.Status) + "&page=" + query.Page, actor, token: token);
    public Task<MigrationRequestInfo> ExecuteMigrationActionAsync(PortalActor actor, MigrationAction request, CancellationToken token = default) => Send<MigrationRequestInfo>("v1/lifecycle/actions", actor, request, token);
    public Task<DeletedCharacterPage> GetDeletedCharactersAsync(PortalActor actor, DeletedCharacterQuery query, CancellationToken token = default) => Send<DeletedCharacterPage>("v1/admin/lifecycle/deleted?realm=" + Uri.EscapeDataString(query.Realm) + "&search=" + Uri.EscapeDataString(query.Search) + "&account=" + Uri.EscapeDataString(query.Account) + "&page=" + query.Page + "&sort=" + Uri.EscapeDataString(query.Sort) + "&descending=" + query.Descending.ToString().ToLowerInvariant(), actor, token: token);
    public Task<RestorePreview> PreviewCharacterRestoreAsync(PortalActor actor, RestorePreviewRequest request, CancellationToken token = default) => Send<RestorePreview>("v1/admin/lifecycle/restore-preview", actor, request, token);
}
