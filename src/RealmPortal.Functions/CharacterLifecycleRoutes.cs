using System.Text.Json;
using Microsoft.Azure.Functions.Worker.Http;
using RealmPortal.Contracts;

namespace RealmPortal.Functions;

public sealed partial class PortalFunctions
{
    private async Task<HttpResponseData> CharacterLifecycleRoute(HttpRequestData request, string path, PortalActor actor, CancellationToken token)
    {
        var service = lifecycle.Service; var q = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        int Page() => q["page"] is null ? 1 : int.TryParse(q["page"], out var page) ? page : throw new DemoException("Érvénytelen keresés.");
        async Task<T> Body<T>() {
            using var buffer = new MemoryStream(); var part = new byte[8192]; int read;
            while ((read = await request.Body.ReadAsync(part, token)) > 0) { if (buffer.Length + read > 3_010_000) throw new DemoException("A csomag túl nagy.", 413); buffer.Write(part, 0, read); }
            buffer.Position = 0; return await JsonSerializer.DeserializeAsync<T>(buffer, Json, token) ?? throw new DemoException("Érvénytelen kérés.");
        }
        if (request.Method == "GET") {
            if (path is "lifecycle/evidence" or "admin/lifecycle/evidence") return await Reply(request, await lifecycle.Evidence.GetMigrationEvidenceAsync(actor, q["id"] ?? "", path.StartsWith("admin/", StringComparison.Ordinal), token));
            if (path is "lifecycle/section" or "admin/lifecycle/section") return await Reply(request, await lifecycle.Evidence.GetMigrationSectionAsync(actor, q["id"] ?? "", q["section"] ?? "", Page(), path.StartsWith("admin/", StringComparison.Ordinal), token));
            if (path == "lifecycle/options") return await Reply(request, await service.GetLifecycleOptionsAsync(actor, q["realm"] ?? "", token));
            if (path is "lifecycle/requests" or "admin/lifecycle/requests") return await Reply(request, await service.GetMigrationRequestsAsync(actor, new(q["realm"] ?? "", q["search"] ?? "", Page(), q["status"] ?? "all"), path.StartsWith("admin/", StringComparison.Ordinal), token));
            if (path == "admin/lifecycle/deleted") {
                var descending = q["descending"] is null || bool.TryParse(q["descending"], out var d) && d;
                if (q["descending"] is not null && !bool.TryParse(q["descending"], out _)) throw new DemoException("Érvénytelen keresés.");
                return await Reply(request, await service.GetDeletedCharactersAsync(actor, new(q["realm"] ?? "", q["search"] ?? "", q["account"] ?? "", Page(), q["sort"] ?? "deleted", descending), token));
            }
        }
        if (request.Method == "POST") {
            if (path == "lifecycle/capture") return await Reply(request, await lifecycle.Evidence.StartMigrationCaptureAsync(actor, await Body<MigrationCaptureRequest>(), token));
            if (path == "lifecycle/upload") return await Reply(request, await lifecycle.Evidence.UploadMigrationEvidenceAsync(actor, await Body<MigrationEvidenceUpload>(), token));
            if (path == "lifecycle/review") return await Reply(request, await lifecycle.Evidence.ReviewMigrationEvidenceAsync(actor, await Body<MigrationEvidenceAction>(), token));
            if (path == "admin/lifecycle/policy") return await Reply(request, await service.SaveLifecyclePolicyAsync(actor, await Body<LifecyclePolicyUpdate>(), token));
            if (path == "lifecycle/drafts") return await Reply(request, await service.CreateMigrationDraftAsync(actor, await Body<MigrationDraftRequest>(), token));
            if (path == "lifecycle/actions") return await Reply(request, await service.ExecuteMigrationActionAsync(actor, await Body<MigrationAction>(), token));
            if (path == "admin/lifecycle/restore-preview") return await Reply(request, await service.PreviewCharacterRestoreAsync(actor, await Body<RestorePreviewRequest>(), token));
        }
        throw new DemoException("A művelet nem található.", 404);
    }
}
