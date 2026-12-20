using RealmPortal.Contracts;
namespace RealmPortal.Dummy;

public sealed partial class DummyEngine
{
    public Task<PortalRuntime> GetRuntimeAsync(CancellationToken token = default) { token.ThrowIfCancellationRequested(); lock(gate) return Task.FromResult(new PortalRuntime("dummy", false, false, settings.Realms.Select(r => new RealmInfo(r.Id,r.Name,r.Enabled)).ToArray(),Welcome:settings.Welcome)); }
    public Task<RegistrationResult> RegisterAsync(RegistrationRequest request, CancellationToken token = default) => throw new DemoException("A regisztráció ebben a módban nem érhető el.", 501);
    public Task<PortalActor> GetSessionAsync(PortalActor actor, CancellationToken token = default) { token.ThrowIfCancellationRequested(); lock(gate) { State(actor); return Task.FromResult(actor); } }
    public Task RevokeSessionAsync(PortalActor actor, CancellationToken token = default) { token.ThrowIfCancellationRequested(); return Task.CompletedTask; }
    public Task<DemoLoginResponse> AuthenticateAsync(DemoLoginRequest request, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        var name = request.Account?.Trim().ToUpperInvariant();
        if (request.Code != "123456" || request.Area is not ("player" or "admin") ||
            request.Area == "admin" && name != "SERVERADMIN" ||
            request.Area == "player" && name is not ("TESTACCOUNT" or "FAMILYTEST"))
            throw new DemoException("Érvénytelen mintakód vagy account.", 401);
        var actor = new PortalActor("family-auth", name == "SERVERADMIN" ? "9001" : name == "FAMILYTEST" ? "102" : "101", name!, request.Area == "admin");
        lock(gate)State(actor);
        return Task.FromResult(new DemoLoginResponse(actor));
    }

    public Task<PortalStatus> GetStatusAsync(CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        lock (gate) return Task.FromResult(new PortalStatus("RealmPortal.Functions", "dummy", false,
            settings.Realms.Select(r => new RealmInfo(r.Id, r.Name, r.Enabled)).ToArray(), Now));
    }

    public Task<RealmProbeResult> ProbeRealmsAsync(PortalActor actor, RealmProbeRequest request, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        lock (gate)
        {
            State(actor); Admin(actor); ValidateRealms(request.Realms);
            return Task.FromResult(new RealmProbeResult("A Functions ellenőrizte a realm-minta formátumát. Mentés és SOAP/SQL-kapcsolat nem történt.", false,
                request.Realms.Select(r => new RealmInfo(r.Id, r.Name, r.Enabled)).ToArray()));
        }
    }

    private static void ValidateRealms(RealmSettings[]? realms)
    {
        if (realms is null || realms.Length > 50 || realms.Any(r => r is null || string.IsNullOrWhiteSpace(r.Id) || string.IsNullOrWhiteSpace(r.Name) || string.IsNullOrWhiteSpace(r.SoapHost) || r.SoapPort < 1 || r.SoapPort > 65535))
            throw new DemoException("Érvényes realmnév, host és 1–65535 port szükséges.");
        if (realms.Select(r => r.Id).Distinct().Count() != realms.Length) throw new DemoException("A RealmId nem lehet duplikált.");
    }
}
