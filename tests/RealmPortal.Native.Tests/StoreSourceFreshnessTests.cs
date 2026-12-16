using Microsoft.EntityFrameworkCore;
using RealmPortal.Contracts;
using RealmPortal.Native.Persistence;
using RealmPortal.Native.Store;
using Xunit;
namespace RealmPortal.Native.Tests;

[Collection("PortalMySql")]
public sealed class StoreSourceFreshnessTests
{
    private static CancellationToken Token=>TestContext.Current.CancellationToken;
    [Fact]public void FingerprintIsOrderIndependentAndChangesWithWorldOrClientData()
    {
        (string,string)[] updates=[("b.sql","B"),("a.sql","A")],files=[("Spell","S"),("Map","M")];
        var original=StoreSourceVersion.Fingerprint(updates,files);
        Assert.Equal(original,StoreSourceVersion.Fingerprint(updates.Reverse(),files.Reverse()));
        Assert.NotEqual(original,StoreSourceVersion.Fingerprint([("a.sql","A"),("b.sql","changed")],files));
        Assert.NotEqual(original,StoreSourceVersion.Fingerprint(updates,[("Spell","changed"),("Map","M")]));
        Assert.NotEqual(original,StoreSourceVersion.Fingerprint(updates.Append(("c.sql","C")),files));
    }
    [Theory][InlineData(true)][InlineData(false)]
    public async Task SourceReplacementPreservesAdministrativeEnablementRulesAndPrices(bool enabled)
    {
        var data=SecurityPersistenceTests.Options();var documents=new MySqlPortalDocumentStore(new(){SecretsKey=new string('a',64)},data);await documents.InitializeAsync(Token);
        var realm="src-"+Guid.NewGuid().ToString("N")[..20];var store=new MySqlStore(data);var now=DateTimeOffset.UtcNow.UtcTicks;
        await store.ReplaceAsync(realm,0,[],"test",now,Token,new string('a',64));
        var policy=new StorePolicy(enabled,"17","3","5",1,[new("epic","Epic",Qualities:[4],Categories:["weapon"],Sources:["raid"])]);
        await store.SavePolicyAsync(realm,policy,"test",now,Token);
        var first=await store.SourceAsync(realm,Token);Assert.NotNull(first);Assert.Equal(new string('a',64),first.SourceFingerprint);
        Assert.Null(await store.ClaimSourceAsync(realm,new string('a',64),now,Token));
        var lease=await store.ClaimSourceAsync(realm,new string('b',64),now,Token);Assert.NotNull(lease);
        Assert.Null(await store.ClaimSourceAsync(realm,new string('b',64),now+1,Token));
        await store.ReplaceAsync(realm,2,[],"source worker",now+2,Token,new string('b',64));
        await store.ReleaseSourceAsync(realm,lease!,Token);
        var after=await store.AdministrationAsync(realm,Token);Assert.Equal(enabled,after.Policy.Enabled);Assert.Equal("17",after.Policy.DefaultPrice);
        Assert.Equal(new[]{4},Assert.Single(after.Policy.Rules!).Qualities);Assert.NotEqual(first.CatalogVersion,after.CatalogVersion);
        Assert.Equal(new string('b',64),(await store.SourceAsync(realm,Token))!.SourceFingerprint);
    }
}
