using System.Globalization;
using RealmPortal.Contracts;
namespace RealmPortal.Native;

public sealed partial class NativeBackend
{
    public async Task AuthorizeLifecycleAsync(PortalActor actor, string realm, bool admin, CancellationToken token)
    {
        actor = await GetSessionAsync(actor, token);
        if (Realm(realm) is null || !(await portalState.Read(token)).Settings.Realms.Any(x => x.Id == realm && x.Enabled)) throw new DemoException("A realm nem elérhető.", 404);
        if (admin && !(await AdminRealms(actor, token)).Any(x => x.Id.ToString(CultureInfo.InvariantCulture) == realm)) throw new DemoException("Ehhez a realmhez nincs adminjog.", 403);
    }
}
