using System.Security.Cryptography;
using System.Text.Json;
using RealmPortal.Contracts;

namespace RealmPortal.Native.Lifecycle;

public sealed class MigrationEvidenceDocument
{
    public MigrationCapture? Capture { get; set; }
    public MigrationPayload? Payload { get; set; }
    public string Envelope { get; set; } = "";
    public string EnvelopeDigest { get; set; } = "";
    public string PayloadDigest { get; set; } = "";
    public string PlanDigest { get; set; } = "";
    public string DestinationName { get; set; } = "";
    public int PolicyRevision { get; set; }
    public MigrationComparison[] Comparisons { get; set; } = [];
    public DateTimeOffset PublicObservedAt { get; set; }
    public List<MigrationReview> Reviews { get; set; } = [];
    public List<MigrationActionReceipt> Actions { get; set; } = [];
}
public sealed record MigrationActionReceipt(string Actor, string RequestId, string Hash);

/// <summary>Portal-only admission. No SOAP commands or native database writes exist in this service.</summary>
public sealed class MigrationEvidenceService(IMigrationEvidenceStore store, IMigrationSourceReader source,
    Func<PortalActor, string, bool, CancellationToken, Task> authorize, Func<string, string> protect, Func<string, string> unprotect,
    TimeProvider time, bool synthetic = false) : IPortalMigrationEvidence
{
    private static readonly SemaphoreSlim UnlockSlots = new(2);
    private MigrationEvidenceDocument Document(MigrationEvidenceRow? row) => row is null || row.Ciphertext.Length == 0 ? new() : JsonSerializer.Deserialize<MigrationEvidenceDocument>(unprotect(row.Ciphertext))!;
    private static DemoException Changed() => new("A kérelem megváltozott. Frissítsd az előnézetet.", 409);
    private async Task<MigrationEvidenceBundle> Authorized(PortalActor actor, string id, bool admin, CancellationToken token)
    {
        if (!Guid.TryParseExact(id, "N", out _)) throw new DemoException("A kérelem nem található.", 404);
        var bundle = await store.ReadEvidence(id, token) ?? throw new DemoException("A kérelem nem található.", 404);
        if (!admin && bundle.Request.ActorKey != LifecycleRules.Actor(actor)) throw new DemoException("A kérelem nem található.", 404);
        await authorize(actor, bundle.Request.Realm, admin, token); return bundle;
    }
    private static void Enabled(MigrationEvidenceChange change)
    {
        if (change.Request.Status == "cancelled" || !change.Policy.MigrationEnabled || !LifecycleRules.Allowed(change.Policy).Contains(change.Request.SourceRealm)) throw new DemoException("A migrálás most nem engedélyezett.", 409);
    }
    private void Save(MigrationEvidenceChange change, MigrationEvidenceDocument doc, PortalActor actor, string action, string? status = null)
    {
        change.Evidence.Ciphertext = protect(JsonSerializer.Serialize(doc)); change.Evidence.Revision++; change.Request.Revision++;
        change.Request.UpdatedTicks = time.GetUtcNow().UtcTicks; if (status is not null) change.Request.Status = status;
        change.ActorId = actor.AccountId; change.ActorName = actor.Name; change.AuditAction = action;
    }
    public async Task<MigrationCapture> StartMigrationCaptureAsync(PortalActor actor, MigrationCaptureRequest request, CancellationToken token = default)
    {
        await Authorized(actor, request.Id, false, token);
        return await store.EditEvidence(request.Id, null, change => {
            Enabled(change); var doc = Document(change.Evidence);
            if (doc.Payload is not null) throw new DemoException("Ehhez a kérelemhez már tartozik csomag. Új exporthoz vondd vissza, és hozz létre új kérelmet.", 409);
            if (doc.Capture is not null && doc.Capture.ExpiresAt > time.GetUtcNow()) return doc.Capture;
            doc.Capture = new(request.Id, Convert.ToHexString(RandomNumberGenerator.GetBytes(24)), time.GetUtcNow().AddHours(24));
            Save(change, doc, actor, "migration-capture"); return doc.Capture;
        }, token);
    }
    public async Task<MigrationEvidenceView> GetMigrationEvidenceAsync(PortalActor actor, string id, bool admin = false, CancellationToken token = default)
    {
        var bundle = await Authorized(actor, id, admin, token); return View(bundle.Request, bundle.Evidence, bundle.Policy, admin);
    }
    public async Task<MigrationEvidenceView> UploadMigrationEvidenceAsync(PortalActor actor, MigrationEvidenceUpload input, CancellationToken token = default)
    {
        LifecycleRules.Name(input.DestinationName);
        if (input.Envelope is null || input.Envelope.Length is < 100 or > MigrationPackageReader.MaximumEnvelopeChars || input.Password is null || input.Password.Length is < 8 or > 128) throw new DemoException("A csomag nem nyitható meg. Ellenőrizd a jelszót és a fájl formátumát.");
        await Authorized(actor, input.Id, false, token);
        if (!await UnlockSlots.WaitAsync(0, token)) throw new DemoException("A csomagellenőrzés foglalt. Próbáld újra később.", 429);
        try {
            var start = await store.EditEvidence(input.Id, null, change => {
                Enabled(change); var doc = Document(change.Evidence);
                if (doc.Payload is not null && (doc.EnvelopeDigest != MigrationPackageReader.Digest(input.Envelope) || doc.DestinationName != input.DestinationName)) throw new DemoException("Ehhez a kérelemhez már tartozik csomag. Új exporthoz vondd vissza, és hozz létre új kérelmet.", 409);
                if (doc.Capture is null || doc.Payload is null && doc.Capture.ExpiresAt < time.GetUtcNow()) throw new DemoException("Az exportkód lejárt. Kérj új kódot, és készíts új exportot.", 409);
                if (change.Evidence.UnlockWindowTicks < time.GetUtcNow().AddMinutes(-15).UtcTicks) { change.Evidence.UnlockWindowTicks = time.GetUtcNow().UtcTicks; change.Evidence.UnlockAttempts = 0; }
                if (change.Evidence.UnlockAttempts >= 10) throw new DemoException("Túl sok jelszópróba. Próbáld újra 15 perc múlva.", 429);
                change.Evidence.UnlockAttempts++; return (Request: change.Request, EvidenceRevision: change.Evidence.Revision, Document: doc);
            }, token);
            // Password is used only in this request, not in a durable command, log, URL or receipt.
            var payload = await Task.Run(() => MigrationPackageReader.Open(input.Envelope, input.Password), token);
            if (payload.Synthetic && !synthetic) throw new DemoException("A tesztcsomag natív környezetben nem használható.", 409);
            if (start.Document.Payload is not null) {
                var existing = await Authorized(actor, input.Id, false, token); return View(existing.Request, existing.Evidence, existing.Policy, false);
            }
            try { MigrationPackageReader.Validate(payload, start.Request, start.Document.Capture!, time.GetUtcNow()); }
            catch (Exception e) when (e is InvalidOperationException or ArgumentException or NullReferenceException) { throw new DemoException("A csomag hiányos, lejárt vagy nem ehhez a kérelemhez tartozik."); }
            var observed = await source.Read(start.Request.SourceRealm, start.Request.SourceName, token);
            var comparisons = MigrationPackageReader.Compare(payload, observed).ToList();
            foreach (var field in new[] { ("race", payload.Source.Race, observed.Race), ("class", payload.Source.Class, observed.Class), ("gender", payload.Source.Gender, observed.Gender) }) comparisons.Add(new(field.Item1, field.Item2 == field.Item3 ? "match" : "conflict", field.Item2, field.Item3));
            return await store.EditEvidence(input.Id, null, change => {
                Enabled(change); if (change.Evidence.Revision != start.EvidenceRevision) throw Changed();
                var doc = Document(change.Evidence); if (doc.Payload is not null) throw Changed();
                doc.Payload = payload; doc.Envelope = input.Envelope; doc.EnvelopeDigest = MigrationPackageReader.Digest(input.Envelope);
                doc.PayloadDigest = MigrationPackageReader.Digest(MigrationPackageReader.Canonical(payload)); doc.DestinationName = input.DestinationName; doc.PolicyRevision = change.Policy.Revision;
                doc.Comparisons = comparisons.ToArray(); doc.PublicObservedAt = observed.ObservedAt;
                doc.PlanDigest = MigrationPackageReader.Digest(MigrationPackageReader.Canonical(new { Version = 1, change.Request.Id, change.Request.ActorKey, change.Request.Realm, doc.DestinationName, doc.PayloadDigest, doc.PolicyRevision, doc.Comparisons, doc.PublicObservedAt }));
                Save(change, doc, actor, "migration-upload", "preview"); return View(change.Request, change.Evidence, change.Policy, false);
            }, token);
        } finally { UnlockSlots.Release(); }
    }
    public async Task<MigrationEvidenceView> ReviewMigrationEvidenceAsync(PortalActor actor, MigrationEvidenceAction input, CancellationToken token = default)
    {
        LifecycleRules.Request(input.RequestId);
        if (input.Action is not ("confirm" or "approve" or "reject") || input.Reason is null || input.Reason.Length > 1000 || input.Reason.Any(c => char.IsControl(c) && c is not ('\r' or '\n' or '\t'))) throw new DemoException("Érvénytelen ellenőrzési döntés.");
        var admin = input.Action is "approve" or "reject"; var bundle = await Authorized(actor, input.Id, admin, token);
        var before = Document(bundle.Evidence); var sourceKey = before.Payload is null ? null : "warmane:" + bundle.Request.SourceRealm.ToLowerInvariant() + ":" + before.Payload.Source.Guid;
        return await store.EditEvidence(input.Id, sourceKey, change => {
            var doc = Document(change.Evidence); var hash = MigrationPackageReader.Digest(MigrationPackageReader.Canonical(input));
            var replay = doc.Actions.SingleOrDefault(x => x.Actor == LifecycleRules.Actor(actor) && x.RequestId == input.RequestId);
            if (replay is not null) { if (replay.Hash != hash) throw Changed(); return View(change.Request, change.Evidence, change.Policy, admin); }
            if (input.Action != "reject") Enabled(change);
            if (doc.Payload is null || change.Evidence.Revision != input.Revision || doc.PlanDigest != input.PlanDigest || doc.Actions.Count >= 30) throw Changed();
            var current = View(change.Request, change.Evidence, change.Policy, admin);
            if (input.Action == "confirm") {
                if (!current.CanConfirm) throw Changed(); Save(change, doc, actor, "migration-confirm", "review-pending");
            } else {
                if (change.Request.Status != "review-pending") throw Changed();
                if (input.Action == "approve") {
                    if (!current.CanApprove || !input.AcceptReportedIdentity) throw new DemoException("A jelentett forrásazonosító és a nem nyilvános adatok elfogadása szükséges.", 409);
                    if (change.Claims.Any(x => x.SourceKey == sourceKey && x.RequestId != input.Id)) throw new DemoException("Ez a forráskarakter már másik átvitelhez tartozik.", 409);
                    change.Claims.Add(new() { SourceKey = sourceKey!, RequestId = input.Id, PlanDigest = doc.PlanDigest, AtTicks = time.GetUtcNow().UtcTicks });
                }
                doc.Reviews.Add(new(input.Action, actor.AccountId, actor.Name, time.GetUtcNow(), input.Reason, doc.PlanDigest, input.AcceptReportedIdentity && input.Action == "approve"));
                change.AuditReason = input.Reason;
                Save(change, doc, actor, "migration-" + input.Action, input.Action == "approve" ? "approved" : "rejected");
            }
            doc.Actions.Add(new(LifecycleRules.Actor(actor), input.RequestId, hash)); change.Evidence.Ciphertext = protect(JsonSerializer.Serialize(doc));
            return View(change.Request, change.Evidence, change.Policy, admin);
        }, token);
    }
    public async Task<MigrationSectionPage> GetMigrationSectionAsync(PortalActor actor, string id, string section, int page = 1, bool admin = false, CancellationToken token = default)
    {
        if (!MigrationPackageReader.SectionKeys.Contains(section) || page is < 1 or > 1000) throw new DemoException("Érvénytelen keresés.");
        var bundle = await Authorized(actor, id, admin, token); var payload = Document(bundle.Evidence).Payload ?? throw new DemoException("Még nincs feltöltött csomag.", 404);
        var data = payload.Sections.Single(x => x.Key == section).Entries; var pages = Math.Max(1, (data.Length + 24) / 25); page = Math.Min(page, pages);
        return new(section, data.Skip((page - 1) * 25).Take(25).ToArray(), data.Length, page, pages);
    }
    private MigrationEvidenceView View(MigrationRequestRow request, MigrationEvidenceRow? evidence, LifecyclePolicy policy, bool admin)
    {
        var doc = Document(evidence); var payload = doc.Payload; var issues = new List<string>();
        var enabled = policy.MigrationEnabled && LifecycleRules.Allowed(policy).Contains(request.SourceRealm);
        if (!enabled) issues.Add("A migrálás most nem engedélyezett.");
        if (payload is not null) {
            if (doc.PolicyRevision != policy.Revision) issues.Add("A migrálási szabályok megváltoztak. Új kérelem és előnézet szükséges.");
            if (payload.Source.Level > policy.MaximumLevel) issues.Add("A forrás szintje meghaladja a beállított korlátot.");
            if (doc.Comparisons.Any(x => x.Result == "conflict")) issues.Add("Az export eltér a nyilvános forrástól. Friss export szükséges.");
            if (doc.PublicObservedAt < time.GetUtcNow().AddHours(-24)) issues.Add("A nyilvános ellenőrzés lejárt. Új kérelem és előnézet szükséges.");
        }
        var valid = enabled && payload is not null && issues.Count == 0;
        var summaries = payload?.Sections.Select(x => new MigrationSectionSummary(x.Key, x.State, x.Entries.Length, "reported")).ToArray() ?? [];
        return new(request.Id, evidence?.Revision ?? 0, request.Status, admin ? null : doc.Capture, doc.DestinationName, payload?.Source.Guid ?? "", doc.PayloadDigest, doc.PlanDigest, doc.PolicyRevision,
            summaries, doc.Comparisons, issues.ToArray(), doc.Reviews.ToArray(), !admin && enabled && payload is null && request.Status != "cancelled",
            !admin && valid && request.Status == "preview", admin && valid && request.Status == "review-pending", false, synthetic);
    }
}
