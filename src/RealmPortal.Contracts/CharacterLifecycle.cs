namespace RealmPortal.Contracts;

public sealed record LifecyclePolicy(string Realm, int Revision = 0, bool MigrationEnabled = false,
    string[]? SourceRealms = null, int AccountLimit = 1, int MaximumLevel = 80);
public sealed record LifecyclePolicyUpdate(string RequestId, LifecyclePolicy Policy);
public sealed record LifecycleReadiness(bool SourceVerification, bool MigrationExecution, bool RestoreExecution,
    string[] Blockers, bool Synthetic = false);
public sealed record LifecycleOptions(LifecyclePolicy Policy, LifecycleReadiness Readiness, string[] SourceRealms);
public sealed record SourceEquipment(int ItemId, string Name);
public sealed record SourceProfession(string Name, int Skill);
public sealed record MigrationSource(string Name, string Realm, int Level, string Race, string Class, string Gender,
    SourceEquipment[] Equipment, SourceProfession[] Professions, DateTimeOffset ObservedAt);
public sealed record MigrationDraftRequest(string RequestId, string Realm, string SourceRealm, string SourceName);
public sealed record MigrationRequestInfo(string Id, string Realm, string AccountId, string SourceRealm, string SourceName,
    string Status, MigrationSource Source, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, string[] Blockers,
    bool CanSubmit = false, string? TargetCharacterId = null);
public sealed record MigrationRequestPage(MigrationRequestInfo[] Rows, int Total, int Page, int Pages);
public sealed record MigrationQuery(string Realm, string Search = "", int Page = 1, string Status = "all");
public sealed record MigrationAction(string Id, string Action);
public sealed record DeletedCharacterQuery(string Realm, string Search = "", string Account = "", int Page = 1,
    string Sort = "deleted", bool Descending = true);
public sealed record DeletedCharacter(string Guid, string Realm, string Name, string OriginalAccountId, string? OriginalAccountName,
    int Level, string Class, DateTimeOffset DeletedAt);
public sealed record DeletedCharacterPage(DeletedCharacter[] Rows, int Total, int Page, int Pages, LifecycleReadiness Readiness);
public sealed record RestorePreviewRequest(string Realm, string Guid, string Name = "");
public sealed record RestorePreview(string Id, DeletedCharacter Character, string Name, DateTimeOffset ExpiresAt,
    string[] Blockers, bool CanRestore = false);

public interface IPortalCharacterLifecycle
{
    Task<LifecycleOptions> GetLifecycleOptionsAsync(PortalActor actor, string realm, CancellationToken token = default);
    Task<LifecyclePolicy> SaveLifecyclePolicyAsync(PortalActor actor, LifecyclePolicyUpdate request, CancellationToken token = default);
    Task<MigrationRequestInfo> CreateMigrationDraftAsync(PortalActor actor, MigrationDraftRequest request, CancellationToken token = default);
    Task<MigrationRequestPage> GetMigrationRequestsAsync(PortalActor actor, MigrationQuery query, bool admin = false, CancellationToken token = default);
    Task<MigrationRequestInfo> ExecuteMigrationActionAsync(PortalActor actor, MigrationAction request, CancellationToken token = default);
    Task<DeletedCharacterPage> GetDeletedCharactersAsync(PortalActor actor, DeletedCharacterQuery query, CancellationToken token = default);
    Task<RestorePreview> PreviewCharacterRestoreAsync(PortalActor actor, RestorePreviewRequest request, CancellationToken token = default);
}
