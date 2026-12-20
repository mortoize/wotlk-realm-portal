using System.Globalization;
using System.Numerics;
using System.Text.Json;
using RealmPortal.Contracts;
namespace RealmPortal.Dummy;

/// <summary>Strictly synthetic, process-local UI backend. No native adapters or connection strings exist.</summary>
public sealed partial class DummyEngine(TimeProvider? clock = null) : IPortalBackend
{
    private readonly object gate = new();
    private readonly TimeProvider time = clock ?? TimeProvider.System;
    private readonly Dictionary<string, AccountState> accounts = new();
    private readonly Dictionary<string, QuoteInfo> quotes = new();
    private readonly Dictionary<string, string> quoteOwners = new();
    private readonly Dictionary<string, (string Payload, string Message)> requests = new();
    private readonly List<CharacterInfo> characters = DemoSeed.Characters().ToList();
    private readonly List<AuditLine> audit = [];
    private AdminSettings settings = CompleteSettings(DemoSeed.Settings());
    private static AdminSettings CompleteSettings(AdminSettings value)=>value with{Prices=ServicePricing.Complete(value.Prices),Services=ServicePricing.CompleteServices(value.Services),Professions=value.Professions??new(Configured:true)};
    private int nextOrder = 1;
    private sealed class AccountState
    {
        public BigInteger Total = 24;
        public string Activity = "no";
        public DateOnly? ProofDay;
        public DateOnly? ClaimedDay;
        public List<OrderInfo> Orders = [];
        public List<LedgerLine> Ledger = [];
        public Dictionary<string, DateTimeOffset> Unstuck = new();
    }
    private DateTimeOffset Now => time.GetUtcNow();
    private DateOnly Today => DateOnly.FromDateTime(Now.UtcDateTime);
    private AccountState State(PortalActor actor)
    {
        if(retiredAccounts.Contains(actor.AccountId))throw new DemoException("Ez az account összevonás után lezárult. A célaccounttal jelentkezz be.",401);
        if (actor.AuthDomainId != "family-auth" || actor.AccountId is not ("101" or "102" or "9001") || actor.IsAdmin && actor.AccountId != "9001") throw new DemoException("Ismeretlen demo account.", 403);
        if (!accounts.TryGetValue(actor.AccountId, out var value)) { value = new(); value.Ledger.Add(new("Kezdő mintaegyenleg", "24", "DEMO", Now)); accounts.Add(actor.AccountId, value); }
        return value;
    }
    private BigInteger Held(AccountState s) => s.Orders.Where(o => o.Status is "waiting" or "unknown" or "queued" or "applying" or "reconciling").Aggregate(BigInteger.Zero, (n, o) => n + BigInteger.Parse(o.Price, CultureInfo.InvariantCulture));
    private static BigInteger Money(string? raw, bool positive = false)
    {
        if (string.IsNullOrEmpty(raw) || raw.Any(c => c < '0' || c > '9') || !BigInteger.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var amount) || positive && amount <= 0) throw new DemoException(positive ? "Pozitív egész SHARD-mennyiséget adj meg." : "Nem negatív egész SHARD-érték szükséges.");
        return amount;
    }
    private CharacterInfo Character(PortalActor a, string? id, bool adminAllowed = false)
    {
        var c = characters.FirstOrDefault(c => c.Id == id) ?? throw new DemoException("Válassz pontos karaktert.");
        if (c.AccountId != a.AccountId && !(adminAllowed && a.IsAdmin)) throw new DemoException("Ez nem a saját karaktered.", 403);
        return c;
    }
    private void Replace(CharacterInfo c) => characters[characters.FindIndex(x => x.Id == c.Id)] = c;
    private void Admin(PortalActor a) { if (!a.IsAdmin) throw new DemoException("Adminjog szükséges.", 403); }
    private void Credit(AccountState s, string name, BigInteger amount, string reference) { s.Total += amount; s.Ledger.Insert(0, new(name, amount.ToString(CultureInfo.InvariantCulture), reference, Now)); }
    private void Reward(AccountState s) { if (s.Activity == "human" && s.ProofDay == Today && s.ClaimedDay != Today) { s.ClaimedDay = Today; Credit(s, "Napi aktivitás · minta", (settings.Policies??new()).DailyRewardAmount, "DAILY-" + Today); } }
    private PortalSnapshot Snapshot(PortalActor a)
    {
        var s = State(a); var held = Held(s); var expiry = new DateTimeOffset(Today.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var admin = a.IsAdmin ? new AdminSnapshot(JsonSerializer.Deserialize<AdminSettings>(JsonSerializer.Serialize(settings))!, characters.ToArray(), accounts.Values.SelectMany(x => x.Orders).OrderByDescending(o => o.CreatedAt).ToArray(), audit.ToArray()) : null;
        return new(a, settings.Realms.Where(x => x.Enabled).Select(x => new RealmInfo(x.Id, x.Name)).ToArray(), characters.Where(c => c.AccountId == a.AccountId).ToArray(), DemoSeed.Products().Where(p => p.Eligible && p.Category is "weapon" or "armor" or "pet" or "mount").ToArray(), DemoSeed.Offers().Where(o => o.Kind != "item" || o.Quality == 4 && o.Tradable).ToArray(), new(s.Total.ToString(), held.ToString(), (s.Total - held).ToString()), new(s.Activity, s.Activity == "human" && s.ProofDay == Today && s.ClaimedDay != Today, s.ClaimedDay == Today, settings.AutomaticRewards, expiry,(settings.Policies??new()).DailyRewardAmount), s.Orders.ToArray(), s.Ledger.ToArray(), "synthetic-pre-icc-v1", admin, settings.Theme);
    }
    public Task<PortalSnapshot> GetSnapshotAsync(PortalActor a, CancellationToken token = default) { token.ThrowIfCancellationRequested(); lock (gate) return Task.FromResult(Snapshot(a)); }
    public Task<CharacterInfo[]> SearchCharactersAsync(PortalActor a, string query, string realm, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested(); lock (gate) { State(a); Admin(a); if (query.Trim().Length < 2) return Task.FromResult(Array.Empty<CharacterInfo>()); return Task.FromResult(characters.Where(c => (realm == "all" || c.RealmId == realm) && (c.Name.Contains(query, StringComparison.OrdinalIgnoreCase) || c.Id.Equals(query, StringComparison.OrdinalIgnoreCase) || c.AccountId.Contains(query) || ("TESTACCOUNT".Contains(query, StringComparison.OrdinalIgnoreCase) && c.AccountId == "101"))).Take(12).ToArray()); }
    }
    public Task<CommandResult> ExecuteAsync(PortalActor a, CommandRequest request, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested(); lock (gate)
        {
            var s = State(a); if (string.IsNullOrWhiteSpace(request.RequestId) || request.RequestId.Length > 128) throw new DemoException("Kérésazonosító szükséges."); var key = a.AccountId + ":" + request.RequestId; var payload = JsonSerializer.Serialize(request);
            if (requests.TryGetValue(key, out var old)) { if (old.Payload != payload) throw new DemoException("Eltérő tartalom ugyanazzal a kérésazonosítóval.", 409); return Task.FromResult(new CommandResult(old.Message, Snapshot(a))); }
            var message = Apply(a, s, request); requests[key] = (payload, message); return Task.FromResult(new CommandResult(message, Snapshot(a)));
        }
    }
}
