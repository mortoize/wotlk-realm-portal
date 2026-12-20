using System.Text.Json;
using System.Text.RegularExpressions;
using RealmPortal.Contracts;

namespace RealmPortal.Native.Addons;

public sealed class AddonCatalogOptions
{
    public string Owner { get; set; } = "mortoize";
    public string GitHubToken { get; set; } = "";
    public bool? BackgroundRefresh { get; set; }
    public const int MaximumSources = 100;
}

public sealed class AddonCatalogState
{
    public string Owner { get; set; } = "";
    public bool Seeded { get; set; }
    // Documents written before versioned defaults implicitly contain the original version-one catalog.
    public int DefaultsVersion { get; set; } = 1;
    public int Revision { get; set; } = 1;
    public int RefreshHours { get; set; } = 6;
    public DateTimeOffset? RetryAt { get; set; }
    public List<AddonSourceState> Sources { get; set; } = [];
    public Dictionary<string, string> Requests { get; set; } = [];
}

public sealed class AddonSourceState
{
    public AddonSource Source { get; set; } = new("", "", "");
    public int Revision { get; set; } = 1;
    public string Status { get; set; } = "pending";
    public string Message { get; set; } = "";
    public DateTimeOffset? CheckedAt { get; set; }
    public DateTimeOffset? PublicUntil { get; set; }
    public DateTimeOffset DueAt { get; set; }
    public string? Lease { get; set; }
    public DateTimeOffset? LeaseUntil { get; set; }
    public string Description { get; set; } = "";
    public bool Fork { get; set; }
    public string? RepositoryEtag { get; set; }
    public string? ReleasesEtag { get; set; }
    public AddonPublishedRelease? Stable { get; set; }
    public AddonPublishedRelease? Rc { get; set; }
}

public sealed record AddonPublishedRelease(AddonRelease Release, string DownloadUrl);
public sealed record AddonFetchResult(bool Public, string Description, AddonPublishedRelease? Stable, AddonPublishedRelease? Rc, string? RepositoryEtag = null, string? ReleasesEtag = null, bool Fork = false);
public sealed record AddonAudit(PortalActor Actor, string Action);

public interface IAddonCatalogStore
{
    Task<AddonCatalogState> ReadAsync(CancellationToken token);
    Task<T> UpdateAsync<T>(Func<AddonCatalogState, T> change, CancellationToken token, AddonAudit? audit = null);
}

public sealed class MemoryAddonCatalogStore : IAddonCatalogStore
{
    private readonly object gate = new();
    private AddonCatalogState state = new();
    public Task<AddonCatalogState> ReadAsync(CancellationToken token)
    { token.ThrowIfCancellationRequested(); lock (gate) return Task.FromResult(Clone(state)); }
    public Task<T> UpdateAsync<T>(Func<AddonCatalogState, T> change, CancellationToken token, AddonAudit? audit = null)
    {
        token.ThrowIfCancellationRequested();
        lock (gate) { var copy = Clone(state); var result = change(copy); state = copy; return Task.FromResult(result); }
    }
    internal static AddonCatalogState Clone(AddonCatalogState value) => JsonSerializer.Deserialize<AddonCatalogState>(JsonSerializer.Serialize(value))!;
}

public static class AddonRules
{
    public static readonly string[] Categories = ["UI", "Raid", "Combat", "Utilities", "Library"];
    private static readonly Regex RepositoryName = new("^[A-Za-z0-9][A-Za-z0-9_.-]{0,99}$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(50));
    public static void Validate(AddonSource source)
    {
        if (source.Id is null || source.Repository is null || source.Name is null || source.Description is null || source.Category is null || source.AssetPattern is null) throw new DemoException("Érvénytelen addonforrás.");
        if (source.Id.Length != 0 && !Guid.TryParseExact(source.Id, "N", out _) || !RepositoryName.IsMatch(source.Repository) || source.Repository.Contains("..", StringComparison.Ordinal) || source.Name.Length is < 1 or > 120 || string.IsNullOrWhiteSpace(source.Name) || source.Description.Length > 1000 || !Categories.Contains(source.Category) || source.SortOrder is < 0 or > 1000)
            throw new DemoException("Érvénytelen addonforrás.");
        if (source.AssetPattern.Length is < 5 or > 160 || !source.AssetPattern.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) || source.AssetPattern.Any(c => char.IsControl(c) || c is '/' or '\\' or ':'))
            throw new DemoException("A csomagnévminta ZIP-fájlra mutasson.");
    }
    public static void Validate(AddonQuery query)
    {
        if (query.Search is null || query.Category is null || query.Channel is null) throw new DemoException("Érvénytelen addonkeresés.");
        if (query.Search.Length > 80 || query.Category != "all" && !Categories.Contains(query.Category) || query.Channel is not ("all" or "stable" or "rc") || query.Page < 1 || query.PageSize is not (12 or 24))
            throw new DemoException("Érvénytelen addonkeresés.");
    }
    public static void Owner(string owner)
    { if (!Regex.IsMatch(owner, "^[A-Za-z0-9][A-Za-z0-9-]{0,38}$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(50))) throw new InvalidOperationException("Invalid addon repository owner."); }
    public static bool GitHubUrl(string url, string owner, string repository, string prefix)
    {
        return url.Length <= 2048 && Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == "https" && uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase) && uri.IsDefaultPort && uri.UserInfo.Length == 0 && uri.Query.Length == 0 && uri.Fragment.Length == 0 && uri.AbsolutePath.StartsWith("/" + owner + "/" + repository + prefix, StringComparison.OrdinalIgnoreCase);
    }
}
