using System.Collections.Concurrent;
using System.Globalization;
using RealmPortal.Contracts;
using RealmPortal.Native.Store;
namespace RealmPortal.Native;

public sealed partial class NativeBackend
{
    private readonly ConcurrentDictionary<int,(DateTimeOffset Until,string Fingerprint)> sourceVersions=new();
    private readonly ConcurrentDictionary<int,SemaphoreSlim> sourceVersionGates=new();
    private async Task<string> CurrentStoreSource(NativeRealm realm,CancellationToken token,bool force=false)
    {
        if(!force&&sourceVersions.TryGetValue(realm.Id,out var cache)&&cache.Until>time.GetUtcNow())return cache.Fingerprint;
        var gate=sourceVersionGates.GetOrAdd(realm.Id,_=>new(1,1));await gate.WaitAsync(token);
        try
        {
            if(!force&&sourceVersions.TryGetValue(realm.Id,out cache)&&cache.Until>time.GetUtcNow())return cache.Fingerprint;
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(TimeSpan.FromSeconds(15));
            var fingerprint=await StoreSourceVersion.ReadAsync(Open,realm.WorldDatabase,options.DbcRoot,timeout.Token);
            sourceVersions[realm.Id]=(time.GetUtcNow().AddSeconds(60),fingerprint);return fingerprint;
        }
        finally{gate.Release();}
    }
    private async Task<bool> StoreSourceReady(NativeRealm realm,CancellationToken token,bool force=false)
    {
        var source=await StoreCatalog.SourceAsync(realm.Id.ToString(CultureInfo.InvariantCulture),token);
        return source is not null&&source.CatalogVersion.Length>0&&source.SourceFingerprint==await CurrentStoreSource(realm,token,force);
    }
    private async Task RequireStoreSource(NativeRealm realm,CancellationToken token,bool force=false)
    {if(!await StoreSourceReady(realm,token,force))throw new DemoException("A Store kínálata frissül. Próbáld újra.",409);}
    public async Task ReconcileStoreSourcesAsync(CancellationToken token=default)
    {
        if(storeCatalog is null)return;
        var settings=(await portalState.ReadConfiguration(token)).Settings;
        foreach(var realm in options.Realms.Where(x=>x.Enabled&&settings.Realms.Any(r=>r.Id==x.Id.ToString(CultureInfo.InvariantCulture)&&r.Enabled)))
        {
            var id=realm.Id.ToString(CultureInfo.InvariantCulture);var stored=await StoreCatalog.SourceAsync(id,token);
            if(stored is null||stored.CatalogVersion.Length==0)continue;
            var current=await CurrentStoreSource(realm,token,true);
            if(stored.SourceFingerprint==current)continue;
            var lease=await StoreCatalog.ClaimSourceAsync(id,current,time.GetUtcNow().UtcTicks,token);if(lease is null)continue;
            try
            {
                var rows=await new StoreImporter(Open,realm.WorldDatabase,new StoreMetadata(options.DbcRoot)).ReadAsync(id,token);
                var after=await CurrentStoreSource(realm,token,true);
                if(after!=current)throw new DemoException("A Store forrásai frissítés közben megváltoztak.",409);
                await StoreCatalog.ReplaceAsync(id,stored.Revision,rows,"Portal source reconciler",time.GetUtcNow().UtcTicks,token,current);
            }
            finally{await StoreCatalog.ReleaseSourceAsync(id,lease,CancellationToken.None);}
        }
    }
}
