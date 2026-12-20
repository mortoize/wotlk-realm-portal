using System.Text.Json;
using RealmPortal.Contracts;

namespace RealmPortal.Native.Addons;

public sealed class AddonCatalogService(IAddonCatalogStore store, IAddonReleaseClient github, AddonCatalogOptions options, TimeProvider time)
{
    private DateTimeOffset Now => time.GetUtcNow();
    private async Task Ensure(CancellationToken token)
    {
        AddonRules.Owner(options.Owner);
        var existing = await store.ReadAsync(token);
        if (existing.Seeded && existing.Owner.Equals(options.Owner, StringComparison.OrdinalIgnoreCase) && existing.DefaultsVersion >= AddonDefaults.Version) return;
        await store.UpdateAsync(s =>
        {
            if (!s.Seeded || !s.Owner.Equals(options.Owner, StringComparison.OrdinalIgnoreCase))
            {
                s.Seeded = true; s.Owner = options.Owner; s.Sources.Clear(); s.Requests.Clear(); s.Revision++; s.DefaultsVersion = AddonDefaults.Version;
                if (options.Owner.Equals("mortoize", StringComparison.OrdinalIgnoreCase)) s.Sources.AddRange(AddonDefaults.Sources.Select(x => new AddonSourceState { Source = x }));
                return true;
            }
            if (s.DefaultsVersion >= AddonDefaults.Version) return false;
            if (options.Owner.Equals("mortoize", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var source in AddonDefaults.Since(s.DefaultsVersion))
                {
                    if (s.Sources.Count >= AddonCatalogOptions.MaximumSources) break;
                    if (s.Sources.Any(x => x.Source.Id == source.Id || x.Source.Repository.Equals(source.Repository, StringComparison.OrdinalIgnoreCase))) continue;
                    s.Sources.Add(new() { Source = source });
                }
            }
            // Apply each catalog addition once; removed old defaults and all existing admin choices stay untouched.
            s.DefaultsVersion = AddonDefaults.Version; s.Revision++; return true;
        }, token);
    }
    public async Task<AddonPage> BrowseAsync(AddonQuery query, CancellationToken token)
    {
        AddonRules.Validate(query); await Ensure(token); var state = await store.ReadAsync(token);
        var candidates = state.Sources.Where(x => x.Source.Enabled && x.CheckedAt is not null && x.PublicUntil > Now && (x.Stable is not null || x.Rc is not null));
        if (query.Search.Trim().Length > 0) candidates = candidates.Where(x => (x.Source.Name + " " + x.Source.Description + " " + x.Description).Contains(query.Search.Trim(), StringComparison.OrdinalIgnoreCase));
        if (query.Category != "all") candidates = candidates.Where(x => x.Source.Category == query.Category);
        if (query.Channel == "stable") candidates = candidates.Where(x => x.Stable is not null);
        if (query.Channel == "rc") candidates = candidates.Where(x => x.Rc is not null);
        var rows = candidates.OrderBy(x => x.Source.SortOrder).ThenBy(x => x.Source.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        var pages = Math.Max(1, (rows.Length + query.PageSize - 1) / query.PageSize); var page = Math.Min(query.Page, pages);
        var result = rows.Skip((page - 1) * query.PageSize).Take(query.PageSize).Select(x => new RecommendedAddon(x.Source.Id, x.Source.Name, x.Source.Description.Length > 0 ? x.Source.Description : x.Description, x.Source.Category, "https://github.com/" + options.Owner + "/" + x.Source.Repository, x.Stable?.Release, x.Rc?.Release, x.CheckedAt!.Value)).ToArray();
        return new(result, rows.Length, page, pages, rows.Select(x => x.CheckedAt).Max());
    }
    public async Task<AddonAdministration> AdministrationAsync(PortalActor actor, CancellationToken token)
    {
        Admin(actor); await Ensure(token); var s = await store.ReadAsync(token);
        return new(s.Revision, s.RefreshHours, options.Owner, options.GitHubToken.Length > 0, s.RetryAt, s.Sources.OrderBy(x => x.Source.SortOrder).ThenBy(x => x.Source.Name).Select(x => new AddonSourceStatus(x.Source, x.Status, x.Message, x.CheckedAt, x.DueAt == default ? null : x.DueAt, x.Stable?.Release.Version, x.Rc?.Release.Version)).ToArray());
    }
    public async Task<AddonAdministration> ChangeAsync(PortalActor actor, AddonAdminCommand command, CancellationToken token)
    {
        Admin(actor);
        if (command.RequestId is null || command.Id is null || command.RequestId.Length is < 1 or > 64 || command.RequestId.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_' or ':' or '.')) || command.Action is not ("save" or "delete" or "refresh" or "settings") || command.RefreshHours is < 1 or > 24) throw new DemoException("Érvénytelen addonkatalógus-művelet.");
        if (command.Action == "save") AddonRules.Validate(command.Source ?? throw new DemoException("Érvénytelen addonforrás."));
        await Ensure(token);
        await store.UpdateAsync(s =>
        {
            var requestKey = actor.AuthDomainId + ":" + actor.AccountId + ":" + command.RequestId; var payload = JsonSerializer.Serialize(command);
            if (s.Requests.TryGetValue(requestKey, out var previous)) { if (previous != payload) throw new DemoException("Azonos kérésazonosítóhoz eltérő tartalom tartozik.", 409); return false; }
            if (s.Revision != command.Revision) throw new DemoException("A beállítás megváltozott. Frissítsd az oldalt.", 409);
            if (command.Action == "save")
            {
                var source = command.Source!; var row = s.Sources.SingleOrDefault(x => x.Source.Id == source.Id);
                if (s.Sources.Any(x => x.Source.Id != source.Id && x.Source.Repository.Equals(source.Repository, StringComparison.OrdinalIgnoreCase))) throw new DemoException("Ez a repository már szerepel a listában.", 409);
                if (row is null)
                {
                    if (source.Id.Length != 0) throw new DemoException("Az addonforrás nem található.", 404);
                    if (s.Sources.Count >= AddonCatalogOptions.MaximumSources) throw new DemoException("Elérted az addonforrások korlátját.");
                    row = new(); s.Sources.Add(row); source = source with { Id = Guid.NewGuid().ToString("N") };
                }
                row.Source = source; row.Revision++; row.DueAt = default; row.PublicUntil = null; row.CheckedAt = null; row.Stable = row.Rc = null; row.RepositoryEtag = row.ReleasesEtag = null; row.Status = "pending"; row.Message = ""; row.Lease = null; row.LeaseUntil = null;
            }
            else if (command.Action == "delete")
            {
                if (s.Sources.RemoveAll(x => x.Source.Id == command.Id) == 0) throw new DemoException("Az addonforrás nem található.", 404);
            }
            else if (command.Action == "refresh")
            {
                var targets = s.Sources.Where(x => x.Source.Enabled && (command.Id.Length == 0 || x.Source.Id == command.Id)).ToArray();
                if (command.Id.Length > 0 && targets.Length == 0) throw new DemoException("Az addonforrás nem található.", 404);
                foreach (var target in targets) target.DueAt = default;
            }
            else { s.RefreshHours = command.RefreshHours; foreach (var target in s.Sources.Where(x => x.Source.Enabled)) target.DueAt = default; }
            s.Revision++; s.Requests[requestKey] = payload;
            while (s.Requests.Count > 100) s.Requests.Remove(s.Requests.Keys.First());
            return true;
        }, token, new(actor, "Addons:" + command.Action));
        return await AdministrationAsync(actor, token);
    }
    private static void Admin(PortalActor actor) { if (!actor.IsAdmin || actor.SecurityOnly) throw new DemoException("Adminjog szükséges.", 403); }

    public async Task<bool> RefreshOneAsync(CancellationToken token)
    {
        await Ensure(token);
        var claimed = await store.UpdateAsync(s =>
        {
            if (s.RetryAt > Now) return null;
            var source = s.Sources.Where(x => x.Source.Enabled && x.DueAt <= Now && (x.LeaseUntil is null || x.LeaseUntil <= Now)).OrderBy(x => x.DueAt).ThenBy(x => x.Source.SortOrder).FirstOrDefault();
            if (source is null) return null;
            source.Lease = Guid.NewGuid().ToString("N"); source.LeaseUntil = Now.AddMinutes(2);
            return JsonSerializer.Deserialize<AddonSourceState>(JsonSerializer.Serialize(source));
        }, token);
        if (claimed is null) return false;
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token); timeout.CancelAfter(TimeSpan.FromSeconds(90));
            var result = await github.FetchAsync(claimed, timeout.Token);
            await store.UpdateAsync(s =>
            {
                var row = Current(s, claimed); if (row is null) return false;
                row.Lease = null; row.LeaseUntil = null; row.CheckedAt = Now; row.DueAt = Now.AddHours(s.RefreshHours); row.Message = "";
                row.Status = result.Public ? "public" : "not-public"; row.PublicUntil = result.Public ? Now.AddHours(Math.Min(24, Math.Max(12, s.RefreshHours * 2))) : null;
                row.Description = result.Description; row.Fork = result.Fork; row.Stable = result.Public ? result.Stable : null; row.Rc = result.Public ? result.Rc : null;
                row.RepositoryEtag = result.Public ? result.RepositoryEtag : null; row.ReleasesEtag = result.Public ? result.ReleasesEtag : null;
                return true;
            }, token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
        catch (Exception e) when (e is AddonRemoteException or HttpRequestException or OperationCanceledException)
        {
            await store.UpdateAsync(s =>
            {
                var row = Current(s, claimed); if (row is null) return false;
                row.Lease = null; row.LeaseUntil = null; row.Status = "error"; row.Message = e is AddonRemoteException remote ? remote.Code : "github-unavailable"; row.DueAt = Now.AddMinutes(15);
                if (e is AddonRemoteException { RetryAt: {} retry }) s.RetryAt = retry > Now ? retry : Now.AddMinutes(1);
                if (e is AddonRemoteException { Code: "github-404" or "github-410" or "repository-moved" }) { row.PublicUntil = null; row.Stable = row.Rc = null; row.RepositoryEtag = row.ReleasesEtag = null; }
                return true;
            }, token);
        }
        return true;
    }
    private static AddonSourceState? Current(AddonCatalogState state, AddonSourceState claimed) => state.Sources.SingleOrDefault(x => x.Source.Id == claimed.Source.Id && x.Source.Enabled && x.Revision == claimed.Revision && x.Lease == claimed.Lease);

    public async Task<AddonDownload> DownloadAsync(string id, string channel, CancellationToken token)
    {
        if (!Guid.TryParseExact(id, "N", out _) || channel is not ("stable" or "rc")) throw new DemoException("A letöltés nem található.", 404);
        await Ensure(token);
        var source = await store.UpdateAsync(s =>
        {
            var row = s.Sources.SingleOrDefault(x => x.Source.Id == id && x.Source.Enabled) ?? throw new DemoException("A letöltés nem található.", 404);
            var cached = channel == "stable" ? row.Stable : row.Rc;
            if (s.RetryAt > Now && !(row.PublicUntil > Now && cached?.Release.Available == true)) throw new DemoException("A GitHub most nem érhető el. Próbáld újra később.", 503);
            if (row.LeaseUntil > Now) throw new DemoException("A letöltés ellenőrzése folyamatban van. Próbáld újra.", 409);
            row.Lease = Guid.NewGuid().ToString("N"); row.LeaseUntil = Now.AddMinutes(2);
            return JsonSerializer.Deserialize<AddonSourceState>(JsonSerializer.Serialize(row))!;
        }, token);
        var selected = channel == "stable" ? source.Stable : source.Rc;
        if (source.PublicUntil > Now && selected?.Release.Available == true)
        {
            bool publicAsset;
            try { publicAsset = await github.IsPublicAssetAsync(source.Source, selected.DownloadUrl, token); }
            catch (Exception e) when (e is AddonRemoteException or HttpRequestException or OperationCanceledException)
            {
                await store.UpdateAsync(s => { var row = Current(s, source); if (row is null) return false; row.Lease = null; row.LeaseUntil = null; return true; }, CancellationToken.None);
                if (e is OperationCanceledException && token.IsCancellationRequested) throw;
                throw new DemoException("A GitHub most nem érhető el. Próbáld újra később.", 503);
            }
            var current = await store.UpdateAsync(s =>
            {
                var row = Current(s, source); if (row is null) return false;
                row.Lease = null; row.LeaseUntil = null;
                if (!publicAsset) { row.PublicUntil = null; row.Stable = row.Rc = null; row.RepositoryEtag = row.ReleasesEtag = null; row.DueAt = default; row.Status = "not-public"; }
                // Asset access does not renew repository metadata freshness or its public-listing lifetime.
                return true;
            }, token);
            if (!current) throw new DemoException("A letöltés megváltozott. Frissítsd az oldalt.", 409);
            if (!publicAsset || !AddonRules.GitHubUrl(selected.DownloadUrl, options.Owner, source.Source.Repository, "/releases/download/")) throw new DemoException("A ZIP-csomag még nem érhető el.", 404);
            return new(selected.DownloadUrl, selected.Release.AssetName, selected.Release.Version);
        }
        // A missing/expired metadata snapshot needs a bounded metadata refresh; no archive is proxied.
        AddonFetchResult fresh;
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token); timeout.CancelAfter(TimeSpan.FromSeconds(90));
            fresh = await github.FetchAsync(source, timeout.Token);
        }
        catch (Exception e) when (e is AddonRemoteException or HttpRequestException or OperationCanceledException)
        {
            await store.UpdateAsync(s =>
            {
                var row = Current(s, source); if (row is null) return false;
                row.Lease = null; row.LeaseUntil = null;
                if (e is AddonRemoteException { RetryAt: {} retry }) s.RetryAt = retry > Now ? retry : Now.AddMinutes(1);
                if (e is AddonRemoteException { Code: "github-404" or "github-410" or "repository-moved" }) { row.PublicUntil = null; row.Stable = row.Rc = null; row.RepositoryEtag = row.ReleasesEtag = null; }
                return true;
            }, CancellationToken.None);
            if (e is OperationCanceledException && token.IsCancellationRequested) throw;
            throw new DemoException("A GitHub most nem érhető el. Próbáld újra később.", 503);
        }
        var published = await store.UpdateAsync(s =>
        {
            var row = Current(s, source); if (row is null) return false;
            row.Lease = null; row.LeaseUntil = null; row.CheckedAt = Now; row.DueAt = Now.AddHours(s.RefreshHours); row.Message = "";
            row.Status = fresh.Public ? "public" : "not-public"; row.PublicUntil = fresh.Public ? Now.AddHours(Math.Min(24, Math.Max(12, s.RefreshHours * 2))) : null;
            row.Description = fresh.Description; row.Fork = fresh.Fork; row.Stable = fresh.Public ? fresh.Stable : null; row.Rc = fresh.Public ? fresh.Rc : null;
            row.RepositoryEtag = fresh.Public ? fresh.RepositoryEtag : null; row.ReleasesEtag = fresh.Public ? fresh.ReleasesEtag : null;
            return true;
        }, token);
        if (!published) throw new DemoException("A letöltés megváltozott. Frissítsd az oldalt.", 409);
        if (!fresh.Public) throw new DemoException("A letöltés nem található.", 404);
        var release = channel == "stable" ? fresh.Stable : fresh.Rc;
        if (release?.Release.Available != true || !AddonRules.GitHubUrl(release.DownloadUrl, options.Owner, source.Source.Repository, "/releases/download/")) throw new DemoException("A ZIP-csomag még nem érhető el.", 404);
        return new(release.DownloadUrl, release.Release.AssetName, release.Release.Version);
    }
}
