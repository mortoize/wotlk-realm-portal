using Microsoft.EntityFrameworkCore;
namespace RealmPortal.Native.Persistence;

public sealed partial class MySqlStore
{
    public async Task<PortalStorePolicyRow?> SourceAsync(string realm,CancellationToken token)
    {await using var db=Context();return await db.StorePolicies.AsNoTracking().SingleOrDefaultAsync(x=>x.RealmId==realm,token);}
    public async Task<string?> ClaimSourceAsync(string realm,string fingerprint,long now,CancellationToken token)
    {
        await using var db=Context();var lease=Guid.NewGuid().ToString("N");var until=now+TimeSpan.FromMinutes(5).Ticks;
        var changed=await db.StorePolicies.Where(x=>x.RealmId==realm&&x.CatalogVersion!=""&&x.SourceFingerprint!=fingerprint&&x.RefreshUntilTicks<=now)
            .ExecuteUpdateAsync(set=>set.SetProperty(x=>x.RefreshLease,lease).SetProperty(x=>x.RefreshUntilTicks,until),token);
        return changed==1?lease:null;
    }
    public async Task ReleaseSourceAsync(string realm,string lease,CancellationToken token)
    {await using var db=Context();await db.StorePolicies.Where(x=>x.RealmId==realm&&x.RefreshLease==lease).ExecuteUpdateAsync(set=>set.SetProperty(x=>x.RefreshLease,(string?)null).SetProperty(x=>x.RefreshUntilTicks,0L),token);}
}
