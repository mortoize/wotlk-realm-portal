using RealmPortal.Contracts;
using RealmPortal.Native.Professions;
using Xunit;
namespace RealmPortal.Native.Tests;

public sealed class ProfessionCatalogCacheTests
{
    [Fact]public async Task ConcurrentRealmLoadsAreSingleFlightAndRefreshAtExpiry()
    {
        var clock=new SecurityClock();var cache=new ProfessionCatalogCache(clock);var reads=0;
        var signal=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var data=new NativeProfessionCatalog(1,"0.1.0-RC1",1,true,true,true,new string('a',64),[]);
        async Task<NativeProfessionCatalog> Load(CancellationToken token){Interlocked.Increment(ref reads);signal.TrySetResult();await release.Task.WaitAsync(token);return data;}
        var first=cache.GetAsync(1,Load,TestContext.Current.CancellationToken);await signal.Task;
        var other=cache.GetAsync(1,Load,TestContext.Current.CancellationToken);release.SetResult();
        await Task.WhenAll(first,other);Assert.Equal(1,reads);Assert.Same(data,await cache.GetAsync(1,Load,TestContext.Current.CancellationToken));
        clock.Current=clock.Current.AddSeconds(30);await cache.GetAsync(1,Load,TestContext.Current.CancellationToken);Assert.Equal(2,reads);
        await cache.GetAsync(2,Load,TestContext.Current.CancellationToken);Assert.Equal(3,reads);
    }
    [Fact]public async Task MissingModuleUsesShortNegativeCacheWithoutPoisoningOtherRealms()
    {
        var clock=new SecurityClock();var cache=new ProfessionCatalogCache(clock);var reads=0;var token=TestContext.Current.CancellationToken;
        Task<NativeProfessionCatalog> Fail(CancellationToken t){reads++;throw new HttpRequestException("Missing native module.");}
        await Assert.ThrowsAsync<HttpRequestException>(()=>cache.GetAsync(1,Fail,token));
        await Assert.ThrowsAsync<DemoException>(()=>cache.GetAsync(1,Fail,token));Assert.Equal(1,reads);
        await Assert.ThrowsAsync<HttpRequestException>(()=>cache.GetAsync(2,Fail,token));Assert.Equal(2,reads);
        clock.Current=clock.Current.AddSeconds(10);await Assert.ThrowsAsync<HttpRequestException>(()=>cache.GetAsync(1,Fail,token));Assert.Equal(3,reads);
    }
    [Theory][InlineData("profession")][InlineData("recipes")]
    public void ProfessionMayBeQueuedOnlineButOtherOfflineServicesKeepTheirGuard(string kind)
    {
        var character=new CharacterInfo("200","42","1","Testchar","priest",80,"Discipline",true,null,"Stormwind","","0",[]);
        var actor=new PortalActor("test","42","ALICE",false);
        PlayerServicePolicy.ValidateCharacter(actor,new(kind,"1","200",Profession:new("engineering")),character);
        Assert.Null(CharacterActionRules.BlockReason(kind,character));
        Assert.Throws<DemoException>(()=>PlayerServicePolicy.ValidateCharacter(actor,new("race","1","200"),character));
        Assert.Throws<DemoException>(()=>PlayerServicePolicy.ValidateCharacter(actor,new(kind,"1","200"),character with{IsBot=true}));
        Assert.Throws<DemoException>(()=>PlayerServicePolicy.ValidateCharacter(actor,new(kind,"1","200"),character with{AccountId="43"}));
    }
}
