using System.Collections.Concurrent;
using RealmPortal.Contracts;
namespace RealmPortal.Native.Professions;

public sealed class ProfessionCatalogCache(TimeProvider time)
{
    private sealed record Entry(DateTimeOffset Until,NativeProfessionCatalog? Catalog);
    private readonly ConcurrentDictionary<uint,Entry> entries=new();
    private readonly ConcurrentDictionary<uint,SemaphoreSlim> gates=new();
    private bool Read(uint realm,out NativeProfessionCatalog? catalog)
    {
        catalog=null;if(!entries.TryGetValue(realm,out var entry)||entry.Until<=time.GetUtcNow())return false;
        if(entry.Catalog is null)throw new DemoException("A profession szolgáltatás most nem érhető el.",503);
        catalog=entry.Catalog;return true;
    }
    public async Task<NativeProfessionCatalog> GetAsync(uint realm,Func<CancellationToken,Task<NativeProfessionCatalog>> load,CancellationToken token)
    {
        if(Read(realm,out var catalog))return catalog!;
        var gate=gates.GetOrAdd(realm,_=>new(1,1));await gate.WaitAsync(token);
        try
        {
            if(Read(realm,out catalog))return catalog!;
            try
            {
                var result=await load(token);entries[realm]=new(time.GetUtcNow().AddSeconds(30),result);return result;
            }
            catch(Exception)when(!token.IsCancellationRequested)
            {entries[realm]=new(time.GetUtcNow().AddSeconds(10),null);throw;}
        }
        finally{gate.Release();}
    }
}
