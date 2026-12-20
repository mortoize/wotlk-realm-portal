using System.Text.Json;

namespace RealmPortal.Contracts;

public sealed record MigrationCapture(string RequestId, string Code, DateTimeOffset ExpiresAt);
public sealed record MigrationCaptureRequest(string Id);
public sealed record MigrationEvidenceUpload(string Id, string Envelope, string Password, string DestinationName);
public sealed record MigrationEvidenceAction(string RequestId, string Id, int Revision, string PlanDigest, string Action,
    string Reason = "", bool AcceptReportedIdentity = false);
public sealed record MigrationSectionSummary(string Key, string State, int Count, string Trust);
public sealed record MigrationComparison(string Field, string Result, string Reported, string Public);
public sealed record MigrationReview(string Decision, string ActorId, string ActorName, DateTimeOffset At, string Reason,
    string PlanDigest, bool AcceptedReportedIdentity);
public sealed record MigrationEvidenceView(string Id, int Revision, string Status, MigrationCapture? Capture,
    string DestinationName, string SourceGuid, string PayloadDigest, string PlanDigest, int PolicyRevision,
    MigrationSectionSummary[] Sections, MigrationComparison[] Comparisons, string[] Issues, MigrationReview[] Reviews,
    bool CanUpload, bool CanConfirm, bool CanApprove, bool CanExecute = false, bool Synthetic = false);
public sealed record MigrationSectionPage(string Key, JsonElement[] Rows, int Total, int Page, int Pages);

// Review intake schema, not a native grant command. Values remain applicant-reported.
public sealed record MigrationPayload(int Version, string RequestId, string CaptureCode, MigrationIdentity Source,
    DateTimeOffset CollectedAt, MigrationPayloadSection[] Sections, bool Synthetic = false);
public sealed record MigrationIdentity(string Guid, string Realm, string Name, int Level, string Race, string Class, string Gender);
public sealed record MigrationPayloadSection(string Key, string State, DateTimeOffset ObservedAt, JsonElement[] Entries);

public interface IPortalMigrationEvidence
{
    Task<MigrationCapture> StartMigrationCaptureAsync(PortalActor actor, MigrationCaptureRequest request, CancellationToken token = default);
    Task<MigrationEvidenceView> GetMigrationEvidenceAsync(PortalActor actor, string id, bool admin = false, CancellationToken token = default);
    Task<MigrationEvidenceView> UploadMigrationEvidenceAsync(PortalActor actor, MigrationEvidenceUpload request, CancellationToken token = default);
    Task<MigrationEvidenceView> ReviewMigrationEvidenceAsync(PortalActor actor, MigrationEvidenceAction request, CancellationToken token = default);
    Task<MigrationSectionPage> GetMigrationSectionAsync(PortalActor actor, string id, string section, int page = 1, bool admin = false, CancellationToken token = default);
}
