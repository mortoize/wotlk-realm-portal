using RealmPortal.Contracts;
namespace RealmPortal.Native;

public sealed partial class NativeBackend
{
    public async Task AuthorizeAddonAdministrationAsync(PortalActor actor, CancellationToken token)
    {
        actor = await GetSessionAsync(actor, token);
        if (actor.SecurityOnly || !await GlobalAdmin(actor, token)) throw new DemoException("Az addonkatalógus kezeléséhez globális adminjog szükséges.", 403);
    }
}
