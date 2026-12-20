using Microsoft.EntityFrameworkCore;
using RealmPortal.Contracts;
using RealmPortal.Native.Addons;
using RealmPortal.Native.Persistence;
using Xunit;
namespace RealmPortal.Native.Tests;

[Collection("PortalMySql")]
public sealed class AddonPersistenceTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private static PortalDbContext Db(PortalDataOptions o) => new(new DbContextOptionsBuilder<PortalDbContext>().UseMySql(o.ConnectionString,new MySqlServerVersion(new Version(8,4,0))).Options);
    [Fact] public async Task CatalogPersistsAcrossInstancesAndConcurrentClaimsHaveOneWinner()
    {
        var options=SecurityPersistenceTests.Options();
        await new MySqlPortalDocumentStore(new(){SecretsKey=new string('a',64),Realms=[new(){Id=1,Host="world",CharacterDatabase="characters",WorldDatabase="world"}]},options).InitializeAsync(Token);
        await using var db=Db(options);await db.AddonCatalog.ExecuteDeleteAsync(Token);
        var a=new MySqlAddonCatalogStore(()=>options,"1");var b=new MySqlAddonCatalogStore(()=>options,"1");
        await a.UpdateAsync(s=>{s.Seeded=true;s.Owner="owner";s.Sources.Add(new(){Source=new(Guid.NewGuid().ToString("N"),"Example","Example"),Stable=new(new("stable","v1","https://github.com/owner/Example/releases/tag/v1",DateTimeOffset.UtcNow,"Example.zip",123,null,true,"available"),"https://github.com/owner/Example/releases/download/v1/Example.zip")});return true;},Token);
        Assert.Equal("v1",Assert.Single((await b.ReadAsync(Token)).Sources).Stable!.Release.Version);
        var winners=await Task.WhenAll(Enumerable.Range(0,8).Select(i=>(i%2==0?a:b).UpdateAsync(s=>{var source=s.Sources[0];if(source.Lease is not null)return false;source.Lease="lease-"+i;return true;},Token)));
        Assert.Single(winners,x=>x);Assert.NotNull((await a.ReadAsync(Token)).Sources[0].Lease);
        var actor=new PortalActor("addons-test","1","GM",true);var audit=new AddonAudit(actor,"Addons:test");
        var before=await db.Receipts.CountAsync(x=>x.Action=="Addons:test",Token);
        await b.UpdateAsync(s=>{s.Revision++;return true;},Token,audit);
        await a.UpdateAsync(_=>false,Token,audit);
        Assert.Equal(before+1,await db.Receipts.CountAsync(x=>x.Action=="Addons:test",Token));
    }
}
