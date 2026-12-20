using System.IO.Enumeration;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using RealmPortal.Contracts;

namespace RealmPortal.Native.Addons;

public interface IAddonReleaseClient
{
    Task<AddonFetchResult> FetchAsync(AddonSourceState source, CancellationToken token);
    Task<bool> IsPublicAssetAsync(AddonSource source, string url, CancellationToken token);
}

public sealed class AddonRemoteException(string code, DateTimeOffset? retryAt = null) : Exception(code)
{
    public string Code { get; } = code;
    public DateTimeOffset? RetryAt { get; } = retryAt;
}

/// <summary>Reads public repository metadata and uploaded release assets, never source archives or binaries.</summary>
public sealed class GitHubAddonClient(HttpClient http, AddonCatalogOptions options) : IAddonReleaseClient
{
    private static readonly Regex RcTag = new(@"(?:^|[-_.])rc[.-]?[1-9][0-9]*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(50));
    private static readonly Regex OtherPrerelease = new(@"(?:^|[-_.])(alpha|beta|rc|dev|nightly|preview)(?:[-_.]?[0-9]*)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(50));
    private const int MaximumBody = 4 * 1024 * 1024;

    public async Task<bool> IsPublicAssetAsync(AddonSource source, string url, CancellationToken token)
    {
        if (!AddonRules.GitHubUrl(url, options.Owner, source.Repository, "/releases/download/")) return false;
        // Anonymous HEAD proves the exact cached package is still public, without spending metadata API quota.
        // Never attach the optional API token or follow the temporary signed asset redirect.
        using var request = new HttpRequestMessage(HttpMethod.Head, url);
        request.Headers.UserAgent.ParseAdd("RealmPortal-addon-catalog/1.0");
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone) return false;
        if ((int)response.StatusCode is 302 or 307)
        {
            var location = response.Headers.Location;
            return location is { IsAbsoluteUri: true } && location.Scheme == "https" && location.IsDefaultPort && location.UserInfo.Length == 0 && location.Host is "release-assets.githubusercontent.com" or "objects.githubusercontent.com";
        }
        if (response.StatusCode == HttpStatusCode.OK) return response.Content.Headers.ContentLength > 0 && response.Content.Headers.ContentType?.MediaType is "application/zip" or "application/octet-stream" or "application/x-zip-compressed";
        throw new AddonRemoteException("asset-unavailable");
    }

    public async Task<AddonFetchResult> FetchAsync(AddonSourceState source, CancellationToken token)
    {
        AddonRules.Owner(options.Owner); AddonRules.Validate(source.Source);
        var repoPath = "repos/" + options.Owner + "/" + source.Source.Repository;
        using var repository = await Get(repoPath, source.RepositoryEtag, token);
        if (repository.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone) return new(false, "", null, null);
        Check(repository);
        var description = source.Description; var fork = false;
        if (repository.StatusCode == HttpStatusCode.NotModified)
        {
            // A 304 is usable only with a previously verified public snapshot.
            if (source.CheckedAt is null || source.RepositoryEtag is null) throw new AddonRemoteException("invalid-metadata");
            fork = source.Fork;
        }
        else
        {
            using var json = await Read(repository, token); var root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("private", out var privacy) || privacy.ValueKind is not (JsonValueKind.True or JsonValueKind.False)) throw new AddonRemoteException("invalid-metadata");
            if (privacy.GetBoolean()) return new(false, "", null, null);
            if (!Text(root, "full_name").Equals(options.Owner + "/" + source.Source.Repository, StringComparison.OrdinalIgnoreCase)) throw new AddonRemoteException("repository-moved");
            description = Text(root, "description"); if (description.Length > 1000) description = description[..1000];
            fork = root.TryGetProperty("fork", out var forkField) && forkField.ValueKind == JsonValueKind.True;
        }
        var repoEtag = repository.Headers.ETag?.ToString() ?? source.RepositoryEtag;
        AddonPublishedRelease? stable = null, rc = null; string? releasesEtag = null;
        for (var page = 1; page <= 10; page++)
        {
            using var response = await Get(repoPath + "/releases?per_page=100&page=" + page, page == 1 ? source.ReleasesEtag : null, token);
            Check(response);
            if (response.StatusCode == HttpStatusCode.NotModified)
            {
                if (page != 1 || source.ReleasesEtag is null || source.CheckedAt is null) throw new AddonRemoteException("invalid-metadata");
                return new(true, description, source.Stable, source.Rc, repoEtag, source.ReleasesEtag, fork);
            }
            using var json = await Read(response, token);
            if (json.RootElement.ValueKind != JsonValueKind.Array) throw new AddonRemoteException("invalid-metadata");
            foreach (var release in json.RootElement.EnumerateArray())
            {
                var candidate = ParseRelease(release, source.Source, fork);
                if (candidate is null) continue;
                if (candidate.Release.Channel == "stable" && (stable is null || candidate.Release.PublishedAt > stable.Release.PublishedAt)) stable = candidate;
                if (candidate.Release.Channel == "rc" && (rc is null || candidate.Release.PublishedAt > rc.Release.PublishedAt)) rc = candidate;
            }
            var more = response.Headers.TryGetValues("Link", out var links) && links.Any(x => x.Contains("rel=\"next\"", StringComparison.Ordinal));
            if (!more)
            {
                // A one-page cache is sufficient for a future 304. Paged snapshots are refetched completely.
                releasesEtag = page == 1 ? response.Headers.ETag?.ToString() : null;
                return new(true, description, stable, rc, repoEtag, releasesEtag, fork);
            }
        }
        throw new AddonRemoteException("release-page-limit");
    }

    private AddonPublishedRelease? ParseRelease(JsonElement release, AddonSource source, bool fork)
    {
        if (release.ValueKind != JsonValueKind.Object || !release.TryGetProperty("draft", out var draft) || draft.ValueKind != JsonValueKind.False || !release.TryGetProperty("prerelease", out var pre) || pre.ValueKind is not (JsonValueKind.True or JsonValueKind.False)) return null;
        var tag = Text(release, "tag_name"); var releaseUrl = Text(release, "html_url");
        if (tag.Length is < 1 or > 200 || !release.TryGetProperty("published_at", out var published) || published.ValueKind != JsonValueKind.String || !published.TryGetDateTimeOffset(out var at) || !AddonRules.GitHubUrl(releaseUrl, options.Owner, source.Repository, "/releases/tag/")) return null;
        var channel = pre.GetBoolean() ? RcTag.IsMatch(tag) ? "rc" : null : OtherPrerelease.IsMatch(tag) ? null : "stable";
        if (channel is null || !release.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array) return null;
        var uploaded = assets.EnumerateArray().Where(a => a.ValueKind == JsonValueKind.Object && Text(a, "state") == "uploaded").ToArray();
        // Fork distributions are our maintained WotLK packages, not imported upstream releases.
        if (fork && !tag.Contains("Mortoize", StringComparison.OrdinalIgnoreCase) && !uploaded.Any(a => Text(a, "name").Contains("Mortoize", StringComparison.OrdinalIgnoreCase))) return null;
        var matching = uploaded.Where(a => Text(a, "name").EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && FileSystemName.MatchesSimpleExpression(source.AssetPattern, Text(a, "name"), true)).ToArray();
        var status = matching.Length == 0 ? "missing-package" : matching.Length > 1 ? "ambiguous-package" : "available";
        var name = ""; var url = ""; long bytes = 0; string? digest = null;
        if (matching.Length == 1)
        {
            var asset = matching[0]; name = Text(asset, "name"); url = Text(asset, "browser_download_url");
            if (!asset.TryGetProperty("size", out var size) || size.ValueKind != JsonValueKind.Number || !size.TryGetInt64(out bytes) || bytes <= 0 || name.Length > 255 || name.Any(c => char.IsControl(c) || c is '/' or '\\') || !AddonRules.GitHubUrl(url, options.Owner, source.Repository, "/releases/download/")) status = "invalid-package";
            var hash = Text(asset, "digest");
            if (Regex.IsMatch(hash, "^sha256:[0-9a-fA-F]{64}$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(50))) digest = hash;
        }
        return new(new(channel, tag, releaseUrl, at, name, bytes, digest, status == "available", status), status == "available" ? url : "");
    }

    private async Task<HttpResponseMessage> Get(string path, string? etag, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.github.com/" + path);
        request.Headers.UserAgent.ParseAdd("RealmPortal-addon-catalog/1.0");
        request.Headers.Accept.Add(new("application/vnd.github+json"));
        request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
        if (options.GitHubToken.Length > 0) request.Headers.Authorization = new("Bearer", options.GitHubToken);
        if (etag is not null && EntityTagHeaderValue.TryParse(etag, out var value)) request.Headers.IfNoneMatch.Add(value);
        return await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
    }
    private static void Check(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode || response.StatusCode == HttpStatusCode.NotModified) return;
        if ((int)response.StatusCode == 429 || response.StatusCode == HttpStatusCode.Forbidden && (response.Headers.RetryAfter is not null || response.Headers.TryGetValues("X-RateLimit-Remaining", out var remaining) && remaining.Contains("0")))
        {
            var retry = DateTimeOffset.UtcNow.AddMinutes(5);
            if (response.Headers.TryGetValues("X-RateLimit-Reset", out var reset) && long.TryParse(reset.FirstOrDefault(), out var seconds) && seconds is > 0 and < 253402300799) retry = DateTimeOffset.FromUnixTimeSeconds(seconds);
            if (response.Headers.RetryAfter?.Date is {} date) retry = date;
            if (response.Headers.RetryAfter?.Delta is {} delta) retry = DateTimeOffset.UtcNow + delta;
            throw new AddonRemoteException("rate-limit", retry);
        }
        throw new AddonRemoteException("github-" + (int)response.StatusCode);
    }
    private static string Text(JsonElement element, string property) => element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";
    private static async Task<JsonDocument> Read(HttpResponseMessage response, CancellationToken token)
    {
        if (response.Content.Headers.ContentLength > MaximumBody) throw new AddonRemoteException("response-too-large");
        await using var input = await response.Content.ReadAsStreamAsync(token); using var output = new MemoryStream(); var buffer = new byte[16384]; int read;
        while ((read = await input.ReadAsync(buffer, token)) > 0) { if (output.Length + read > MaximumBody) throw new AddonRemoteException("response-too-large"); await output.WriteAsync(buffer.AsMemory(0, read), token); }
        try { return JsonDocument.Parse(output.ToArray(), new() { MaxDepth = 32 }); }
        catch (JsonException) { throw new AddonRemoteException("invalid-metadata"); }
    }
}
