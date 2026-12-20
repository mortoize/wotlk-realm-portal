namespace RealmPortal.Contracts;

public sealed record AddonQuery(string Search = "", string Category = "all", string Channel = "all", int Page = 1, int PageSize = 12);
public sealed record AddonRelease(string Channel, string Version, string ReleaseUrl, DateTimeOffset PublishedAt, string AssetName, long Bytes, string? Digest, bool Available, string PackageStatus);
public sealed record RecommendedAddon(string Id, string Name, string Description, string Category, string RepositoryUrl, AddonRelease? Stable, AddonRelease? Rc, DateTimeOffset CheckedAt);
public sealed record AddonPage(RecommendedAddon[] Rows, int Total, int Page, int Pages, DateTimeOffset? CheckedAt);
public sealed record AddonDownload(string Url, string FileName, string Version);
public sealed record AddonSource(string Id, string Repository, string Name, string Description = "", string Category = "Utilities", string AssetPattern = "*.zip", bool Enabled = true, int SortOrder = 0);
public sealed record AddonSourceStatus(AddonSource Source, string Status, string Message, DateTimeOffset? CheckedAt, DateTimeOffset? NextCheck, string? Stable, string? Rc);
public sealed record AddonAdministration(int Revision, int RefreshHours, string Owner, bool TokenConfigured, DateTimeOffset? RetryAt, AddonSourceStatus[] Sources);
public sealed record AddonAdminCommand(string RequestId, int Revision, string Action, AddonSource? Source = null, string Id = "", int RefreshHours = 6);

public interface IPortalAddons
{
    Task<AddonPage> GetAddonsAsync(AddonQuery query, CancellationToken token = default);
    Task<AddonDownload> GetAddonDownloadAsync(string id, string channel, CancellationToken token = default);
    Task<AddonAdministration> GetAddonAdministrationAsync(PortalActor actor, CancellationToken token = default);
    Task<AddonAdministration> ExecuteAddonAdministrationAsync(PortalActor actor, AddonAdminCommand command, CancellationToken token = default);
}
