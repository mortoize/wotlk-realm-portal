using RealmPortal.Contracts;
namespace RealmPortal.Web.Services;

public sealed partial class HttpPortalBackend
{
    public Task<MigrationCapture> StartMigrationCaptureAsync(PortalActor actor, MigrationCaptureRequest request, CancellationToken token = default) => Send<MigrationCapture>("v1/lifecycle/capture", actor, request, token);
    public Task<MigrationEvidenceView> GetMigrationEvidenceAsync(PortalActor actor, string id, bool admin = false, CancellationToken token = default) => Send<MigrationEvidenceView>("v1/" + (admin ? "admin/" : "") + "lifecycle/evidence?id=" + Uri.EscapeDataString(id), actor, token: token);
    public Task<MigrationEvidenceView> UploadMigrationEvidenceAsync(PortalActor actor, MigrationEvidenceUpload request, CancellationToken token = default) => Send<MigrationEvidenceView>("v1/lifecycle/upload", actor, request, token);
    public Task<MigrationEvidenceView> ReviewMigrationEvidenceAsync(PortalActor actor, MigrationEvidenceAction request, CancellationToken token = default) => Send<MigrationEvidenceView>("v1/lifecycle/review", actor, request, token);
    public Task<MigrationSectionPage> GetMigrationSectionAsync(PortalActor actor, string id, string section, int page = 1, bool admin = false, CancellationToken token = default) => Send<MigrationSectionPage>("v1/" + (admin ? "admin/" : "") + "lifecycle/section?id=" + Uri.EscapeDataString(id) + "&section=" + Uri.EscapeDataString(section) + "&page=" + page, actor, token: token);
}
