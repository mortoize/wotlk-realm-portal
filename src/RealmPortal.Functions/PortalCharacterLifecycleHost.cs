using RealmPortal.Contracts;
using RealmPortal.Native;
using RealmPortal.Native.Lifecycle;

namespace RealmPortal.Functions;

public sealed class PortalCharacterLifecycleHost
{
    public IPortalCharacterLifecycle Service { get; }
    public IPortalMigrationEvidence Evidence { get; }
    public PortalCharacterLifecycleHost(PortalEngineHost portal)
    {
        var native = portal.Mode == "Native";
        ILifecycleStore store = native ? new MySqlLifecycleStore(() => { portal.Data.Validate(portal.Native); return portal.Data; }) : new MemoryLifecycleStore();
        IMigrationSourceReader source = native ? new WarmaneSourceClient(new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(15) }, TimeProvider.System) : new SampleSource();
        IDeletedCharacterReader deleted = native ? new DeletedCharacterReader(() => portal.Native) : new SampleDeleted();
        async Task Authorize(PortalActor actor, string realm, bool admin, CancellationToken token) {
            var engine = await portal.GetEngineAsync(token);
            if (engine is NativeBackend backend) { await backend.AuthorizeLifecycleAsync(actor, realm, admin, token); return; }
            if (admin && !actor.IsAdmin) throw new DemoException("Adminjog szükséges.", 403);
            if (!(await engine.GetRuntimeAsync(token)).Realms.Any(r => r.Id == realm)) throw new DemoException("A realm nem található.", 404);
        }
        Service = new CharacterLifecycleService(store, source, deleted, Authorize, TimeProvider.System, !native);
        var demoKey = native ? null : System.Security.Cryptography.RandomNumberGenerator.GetBytes(32);
        RealmPortal.Native.Security.SecurityProtector Protector() => new(native ? Convert.FromHexString(portal.Native.SecretsKey) : demoKey!);
        Evidence = new MigrationEvidenceService((IMigrationEvidenceStore)store, source, Authorize, value => Protector().Protect(value), value => Protector().Unprotect(value), TimeProvider.System, !native);
    }
    private sealed class SampleSource : IMigrationSourceReader
    {
        public Task<MigrationSource> Read(string realm, string name, CancellationToken token) {
            token.ThrowIfCancellationRequested(); return Task.FromResult(new MigrationSource(name, realm, 80, "Human", "Paladin", "Male", [new(50452, "Wodin's Lucky Necklace")], [new("Blacksmithing", 450)], DateTimeOffset.UtcNow));
        }
    }
    private sealed class SampleDeleted : IDeletedCharacterReader
    {
        private static DeletedCharacter[] Rows(string realm) => [new("701", realm, "Oldguardian", "101", "TESTACCOUNT", 80, "Paladin", DateTimeOffset.FromUnixTimeSeconds(1797681600)), new("702", realm, "Frostwander", "102", "FAMILYTEST", 70, "Mage", DateTimeOffset.FromUnixTimeSeconds(1797595200))];
        public Task<(DeletedCharacter[] Rows, int Total)> Read(DeletedCharacterQuery query, CancellationToken token) {
            token.ThrowIfCancellationRequested(); var rows = Rows(query.Realm).Where(x => (x.Name.Contains(query.Search, StringComparison.OrdinalIgnoreCase) || x.Guid == query.Search) && (query.Account.Length == 0 || x.OriginalAccountId == query.Account || x.OriginalAccountName!.Contains(query.Account, StringComparison.OrdinalIgnoreCase))).ToArray(); return Task.FromResult((rows, rows.Length));
        }
        public Task<DeletedCharacter?> Find(string realm, string guid, CancellationToken token) { token.ThrowIfCancellationRequested(); return Task.FromResult(Rows(realm).SingleOrDefault(x => x.Guid == guid)); }
    }
}
