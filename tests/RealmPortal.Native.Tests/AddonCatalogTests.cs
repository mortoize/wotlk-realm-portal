using System.Net;
using System.Text;
using System.Text.Json;
using RealmPortal.Contracts;
using RealmPortal.Native.Addons;
using Xunit;

namespace RealmPortal.Native.Tests;

public sealed class AddonCatalogTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private static readonly AddonSource Source = new("0123456789abcdef0123456789abcdef", "Example-WOTLK", "Example", AssetPattern: "Example-*.zip");
    private static readonly PortalActor Admin = new("test", "1", "GM", true);
    private sealed class Clock : TimeProvider { public DateTimeOffset Current = DateTimeOffset.Parse("2026-12-20T12:00:00Z"); public override DateTimeOffset GetUtcNow() => Current; }
    private sealed class Handler(Func<HttpRequestMessage, int, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public int Count;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) { Assert.Equal(request.Method == HttpMethod.Head ? "github.com" : "api.github.com", request.RequestUri!.Host); return Task.FromResult(respond(request, Interlocked.Increment(ref Count))); }
    }
    private sealed class Remote : IAddonReleaseClient
    {
        public AddonFetchResult Result = Published(); public int Calls, AssetChecks;
        public Func<Task>? Wait;
        public async Task<AddonFetchResult> FetchAsync(AddonSourceState source, CancellationToken token) { Interlocked.Increment(ref Calls); if (Wait is not null) await Wait(); token.ThrowIfCancellationRequested(); return Result; }
        public async Task<bool> IsPublicAssetAsync(AddonSource source, string url, CancellationToken token) { Interlocked.Increment(ref AssetChecks); if (Wait is not null) await Wait(); token.ThrowIfCancellationRequested(); return Result.Public; }
    }
    private static HttpResponseMessage Json(object body, HttpStatusCode status = HttpStatusCode.OK) => new(status) { Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json") };
    private static object Repository(bool privacy = false, bool fork = false) => new { @private = privacy, fork, full_name = "owner/Example-WOTLK", description = "Public addon" };
    private static object Asset(string name = "Example-1.zip", string? url = null) => new { name, state = "uploaded", size = 12345L, browser_download_url = url ?? "https://github.com/owner/Example-WOTLK/releases/download/v1/" + name, digest = "sha256:" + new string('a',64) };
    private static object Release(string tag, bool pre = false, string at = "2026-12-19T10:00:00Z", object[]? assets = null, bool draft = false) => new { tag_name = tag, prerelease = pre, published_at = at, created_at = "2020-01-01T00:00:00Z", draft, html_url = "https://github.com/owner/Example-WOTLK/releases/tag/" + tag, assets = assets ?? [Asset()] };
    private static AddonFetchResult Published() => new(true, "Public addon", new(new("stable", "v1", "https://github.com/owner/Example-WOTLK/releases/tag/v1", DateTimeOffset.Parse("2026-12-19T00:00:00Z"), "Example-1.zip", 12345, null, true, "available"), "https://github.com/owner/Example-WOTLK/releases/download/v1/Example-1.zip"), null);
    private static GitHubAddonClient Client(Handler handler) => new(new(handler), new() { Owner = "owner" });
    private static async Task<(MemoryAddonCatalogStore Store, Remote Remote, Clock Clock, AddonCatalogService Service)> Fixture()
    {
        var store = new MemoryAddonCatalogStore(); var remote = new Remote(); var clock = new Clock(); var service = new AddonCatalogService(store, remote, new() { Owner = "owner" }, clock);
        var admin = await service.AdministrationAsync(Admin, Token);
        await service.ChangeAsync(Admin, new("create", admin.Revision, "save", Source with { Id = "" }), Token);
        return (store, remote, clock, service);
    }
    [Fact] public async Task LegacyCatalogAddsOnlyNewForksOnceAndPreservesAdminChoices()
    {
        var store=new MemoryAddonCatalogStore();var firstFork=AddonDefaults.Since(1).First();
        var edited=AddonDefaults.Sources[1] with{Name="Admin's name",Enabled=false,AssetPattern="kept-*.zip",SortOrder=999};
        var manual=firstFork with{Id=Guid.NewGuid().ToString("N"),Name="Manual fork",Enabled=false};
        await store.UpdateAsync(s=>{s.Seeded=true;s.Owner="mortoize";s.Sources=[new(){Source=edited,Revision=8,RepositoryEtag="\"keep\""},new(){Source=manual}];s.Requests["keep-request"]="payload";s.Revision=42;return true;},Token);
        var service=new AddonCatalogService(store,new Remote(),new(),new Clock());
        var upgraded=await service.AdministrationAsync(Admin,Token);Assert.Equal(43,upgraded.Revision);Assert.Equal(5,upgraded.Sources.Length);
        Assert.Equal(edited,upgraded.Sources.Single(x=>x.Source.Id==edited.Id).Source);Assert.Equal(manual,upgraded.Sources.Single(x=>x.Source.Id==manual.Id).Source);
        Assert.DoesNotContain(upgraded.Sources,x=>x.Source.Repository==AddonDefaults.Sources[0].Repository);
        var snapshot=await store.ReadAsync(Token);Assert.Equal(AddonDefaults.Version,snapshot.DefaultsVersion);Assert.Equal("payload",snapshot.Requests["keep-request"]);Assert.Equal("\"keep\"",snapshot.Sources.Single(x=>x.Source.Id==edited.Id).RepositoryEtag);
        var removed=upgraded.Sources.Single(x=>x.Source.Repository=="ElvUI_DTBars2").Source;
        var afterDelete=await service.ChangeAsync(Admin,new("remove-fork",upgraded.Revision,"delete",Id:removed.Id),Token);
        var reopened=new AddonCatalogService(store,new Remote(),new(),new Clock());var again=await reopened.AdministrationAsync(Admin,Token);
        Assert.Equal(afterDelete.Revision,again.Revision);Assert.DoesNotContain(again.Sources,x=>x.Source.Id==removed.Id);
    }
    [Fact] public async Task ConcurrentInitializationIncludesAllCuratedForksExactlyOnce()
    {
        var store=new MemoryAddonCatalogStore();var service=new AddonCatalogService(store,new Remote(),new(),new Clock());
        await Task.WhenAll(Enumerable.Range(0,8).Select(_=>service.AdministrationAsync(Admin,Token)));
        var state=await store.ReadAsync(Token);Assert.Equal(29,state.Sources.Count);Assert.Equal(29,state.Sources.Select(x=>x.Source.Id).Distinct().Count());Assert.Equal(29,state.Sources.Select(x=>x.Source.Repository).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        foreach(var name in new[]{"ElvUI","WeakAuras-WotLK","DBM-Warmane","Cell-WotLK","ElvUI_AddOnSkins","ElvUI_ProjectZidras","WotLK-RSA","LibGetFrame","ElvUI_Enhanced","ElvUI_CustomTweaks","ElvUI_DTBars2","ElvUI_MicrobarEnhancement"})
            Assert.Contains(state.Sources,x=>x.Source.Repository==name);
        foreach(var row in state.Sources)AddonRules.Validate(row.Source);
    }
    [Theory] [InlineData("mortoize",100)] [InlineData("other-owner",1)]
    public async Task DefaultUpgradeRespectsCapacityAndDoesNotSeedOtherOwners(string owner,int count)
    {
        var store=new MemoryAddonCatalogStore();await store.UpdateAsync(s=>{s.Seeded=true;s.Owner=owner;s.Sources=Enumerable.Range(0,count).Select(i=>new AddonSourceState{Source=new(Guid.NewGuid().ToString("N"),"Custom-"+i,"Custom "+i)}).ToList();return true;},Token);
        var service=new AddonCatalogService(store,new Remote(),new(){Owner=owner},new Clock());var result=await service.AdministrationAsync(Admin,Token);Assert.Equal(count,result.Sources.Length);Assert.Equal(AddonDefaults.Version,(await store.ReadAsync(Token)).DefaultsVersion);
    }
    [Theory]
    [InlineData(true)] [InlineData(false)]
    public async Task PrivateOrMissingRepositoryNeverRequestsReleases(bool privacy)
    {
        var handler = new Handler((_, _) => privacy ? Json(Repository(true)) : Json(new {}, HttpStatusCode.NotFound));
        Assert.False((await Client(handler).FetchAsync(new() { Source = Source }, Token)).Public); Assert.Equal(1, handler.Count);
    }
    [Fact] public async Task SelectsLatestPublishedIndependentlyAndSkipsDraftBetaAndIncorrectFlags()
    {
        var h = new Handler((_, n) => n == 1 ? Json(Repository()) : Json(new[] { Release("v1"), Release("v2", at:"2026-12-20T00:00:00Z"), Release("v3-RC1", true), Release("v3-RC2",true,"2026-12-20T01:00:00Z"), Release("v4-beta1",true), Release("v4-RC3"), Release("v5",true), Release("v6",draft:true) }));
        var result = await Client(h).FetchAsync(new() { Source = Source }, Token);
        Assert.Equal("v2", result.Stable!.Release.Version); Assert.Equal("v3-RC2", result.Rc!.Release.Version); Assert.True(result.Stable.Release.Available);
    }
    [Theory] [InlineData(false)] [InlineData(true)]
    public async Task LatestWithoutOneMatchingZipDoesNotFallBackToOldPackage(bool ambiguous)
    {
        var h = new Handler((_, n) => n == 1 ? Json(Repository()) : Json(new[] { Release("v1"), Release("v2", at:"2026-12-20T00:00:00Z", assets:ambiguous ? [Asset(),Asset("Example-other.zip")] : []) }));
        var r = await Client(h).FetchAsync(new() { Source = Source }, Token);
        Assert.Equal("v2", r.Stable!.Release.Version); Assert.False(r.Stable.Release.Available); Assert.Empty(r.Stable.DownloadUrl);
    }
    [Theory]
    [InlineData("https://evil.example/owner/Example-WOTLK/releases/download/v1/x.zip")]
    [InlineData("https://github.com/other/Example-WOTLK/releases/download/v1/x.zip")]
    [InlineData("https://github.com/owner/Example-WOTLK/releases/download/v1/x.zip?token=secret")]
    [InlineData("http://github.com/owner/Example-WOTLK/releases/download/v1/x.zip")]
    public async Task RejectsUnsafePackageDestinations(string url)
    {
        var h = new Handler((_, n) => n == 1 ? Json(Repository()) : Json(new[] { Release("v1",assets:[Asset(url:url)]) }));
        var r = await Client(h).FetchAsync(new() { Source = Source }, Token); Assert.False(r.Stable!.Release.Available); Assert.Empty(r.Stable.DownloadUrl);
    }
    [Fact] public async Task ForkRequiresOwnDistributionMarker()
    {
        var h = new Handler((_, n) => n == 1 ? Json(Repository(fork:true)) : Json(new[] { Release("v9",at:"2026-12-20T00:00:00Z"), Release("v1",assets:[Asset("Example-Mortoize.zip")]) }));
        var r = await Client(h).FetchAsync(new() { Source = Source }, Token); Assert.Equal("v1", r.Stable!.Release.Version);
    }
    [Fact] public async Task UsesConditionalHeadersAndPreviouslyVerifiedSnapshot()
    {
        var cached = Published(); var h = new Handler((q, _) => { Assert.Single(q.Headers.IfNoneMatch); return new(HttpStatusCode.NotModified); });
        var r = await Client(h).FetchAsync(new() { Source = Source, CheckedAt = DateTimeOffset.UtcNow, RepositoryEtag = "\"repo\"", ReleasesEtag = "\"releases\"", Stable = cached.Stable }, Token);
        Assert.Equal(cached.Stable, r.Stable); Assert.Equal(2,h.Count);
    }
    [Fact] public async Task PaginationReadsAllPagesAndDoesNotReuseSinglePageEtag()
    {
        var h = new Handler((q,n) => { if(n==1)return Json(Repository()); var response=Json(new[]{Release(n==2?"v1":"v2",at:n==2?"2026-12-19T00:00:00Z":"2026-12-20T00:00:00Z")}); if(n==2)response.Headers.Add("Link","<https://evil.example>; rel=\"next\""); else Assert.Contains("page=2",q.RequestUri!.Query);return response; });
        var r=await Client(h).FetchAsync(new(){Source=Source},Token);Assert.Equal("v2",r.Stable!.Release.Version);Assert.Null(r.ReleasesEtag);Assert.Equal(3,h.Count);
    }
    [Theory] [InlineData(429)] [InlineData(403)] public async Task RateLimitRetainsRetryTimeAndStopsBeforeReleases(int status)
    {
        var h=new Handler((_,_)=>{var r=Json(new{},(HttpStatusCode)status);r.Headers.RetryAfter=new(TimeSpan.FromMinutes(2));return r;});
        var error=await Assert.ThrowsAsync<AddonRemoteException>(()=>Client(h).FetchAsync(new(){Source=Source},Token));Assert.Equal("rate-limit",error.Code);Assert.NotNull(error.RetryAt);Assert.Equal(1,h.Count);
    }
    [Fact] public async Task MalformedAssetSizeAndOversizedMetadataFailClosed()
    {
        var h=new Handler((_,n)=>n==1?Json(Repository()):Json(new[]{Release("v1",assets:[new{name="Example-1.zip",state="uploaded",size="invalid",browser_download_url="https://github.com/owner/Example-WOTLK/releases/download/v1/Example-1.zip"}])}));
        Assert.False((await Client(h).FetchAsync(new(){Source=Source},Token)).Stable!.Release.Available);
        var oversized=new Handler((_,_)=>{var response=Json(new{});response.Content.Headers.ContentLength=5*1024*1024;return response;});
        Assert.Equal("response-too-large",(await Assert.ThrowsAsync<AddonRemoteException>(()=>Client(oversized).FetchAsync(new(){Source=Source},Token))).Code);
    }
    [Fact] public async Task AdministrationRequiresAdminAndRequestReplayDoesNotDuplicateSource()
    {
        var f=await Fixture();var before=await f.Service.AdministrationAsync(Admin,Token);Assert.Single(before.Sources);
        await Assert.ThrowsAsync<DemoException>(()=>f.Service.AdministrationAsync(Admin with{IsAdmin=false},Token));
        var command=new AddonAdminCommand("edit",before.Revision,"save",before.Sources[0].Source with{Name="Changed"});
        var one=await f.Service.ChangeAsync(Admin,command,Token);var replay=await f.Service.ChangeAsync(Admin,command,Token);Assert.Equal(one.Revision,replay.Revision);Assert.Single(replay.Sources);
        await Assert.ThrowsAsync<DemoException>(()=>f.Service.ChangeAsync(Admin,command with{Source=command.Source! with{Name="Mismatch"}},Token));
    }
    [Fact] public async Task PublicCatalogExpiresAndPrivateRefreshClearsImmediately()
    {
        var f=await Fixture();Assert.True(await f.Service.RefreshOneAsync(Token));Assert.Single((await f.Service.BrowseAsync(new(),Token)).Rows);
        f.Clock.Current=f.Clock.Current.AddHours(13);Assert.Empty((await f.Service.BrowseAsync(new(),Token)).Rows);
        f.Remote.Result=new(false,"",null,null);Assert.True(await f.Service.RefreshOneAsync(Token));Assert.Empty((await f.Service.BrowseAsync(new(),Token)).Rows);
    }
    [Fact] public async Task DownloadRechecksPrivacyInsteadOfTrustingCachedPublicFlag()
    {
        var f=await Fixture();await f.Service.RefreshOneAsync(Token);var page=await f.Service.BrowseAsync(new(),Token);f.Remote.Result=new(false,"",null,null);
        var error=await Assert.ThrowsAsync<DemoException>(()=>f.Service.DownloadAsync(page.Rows[0].Id,"stable",Token));Assert.Equal(404,error.StatusCode);Assert.Equal(1,f.Remote.Calls);Assert.Equal(1,f.Remote.AssetChecks);Assert.Empty((await f.Service.BrowseAsync(new(),Token)).Rows);
    }
    [Fact] public async Task SourceDisabledDuringFetchCannotPublishOrRedirectAndLeasePreventsDuplicateWork()
    {
        var f=await Fixture();var entered=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);var release=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        f.Remote.Wait=async()=>{entered.SetResult();await release.Task;};var refresh=f.Service.RefreshOneAsync(Token);await entered.Task;
        Assert.False(await f.Service.RefreshOneAsync(Token));var admin=await f.Service.AdministrationAsync(Admin,Token);var source=admin.Sources[0].Source;
        await Assert.ThrowsAsync<DemoException>(()=>f.Service.DownloadAsync(source.Id,"stable",Token));
        await f.Service.ChangeAsync(Admin,new("disable",admin.Revision,"save",source with{Enabled=false}),Token);release.SetResult();await refresh;
        Assert.Empty((await f.Service.BrowseAsync(new(),Token)).Rows);Assert.Equal(1,f.Remote.Calls);
    }
    [Fact] public async Task DownloadUsesSameLeaseGuardWhenSourceChanges()
    {
        var f=await Fixture();await f.Service.RefreshOneAsync(Token);var admin=await f.Service.AdministrationAsync(Admin,Token);var source=admin.Sources[0].Source;
        var entered=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);var release=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);f.Remote.Wait=async()=>{entered.SetResult();await release.Task;};
        var download=f.Service.DownloadAsync(source.Id,"stable",Token);await entered.Task;await f.Service.ChangeAsync(Admin,new("delete",admin.Revision,"delete",Id:source.Id),Token);release.SetResult();
        Assert.Equal(409,(await Assert.ThrowsAsync<DemoException>(()=>download)).StatusCode);Assert.Empty((await f.Service.BrowseAsync(new(),Token)).Rows);
    }
    [Fact] public async Task OwnerChangeCannotExposePreviousOwnersCatalog()
    {
        var f=await Fixture();await f.Service.RefreshOneAsync(Token);var next=new AddonCatalogService(f.Store,f.Remote,new(){Owner="other"},f.Clock);Assert.Empty((await next.BrowseAsync(new(),Token)).Rows);
    }
    [Theory]
    [InlineData(302,"https://release-assets.githubusercontent.com/published.zip?public=signed",true)]
    [InlineData(302,"https://objects.githubusercontent.com/published.zip?public=signed",true)]
    [InlineData(302,"https://github.com/login",false)]
    [InlineData(302,"https://evil.example/asset.zip",false)]
    [InlineData(302,"http://release-assets.githubusercontent.com/published.zip",false)]
    [InlineData(404,"",false)]
    public async Task ExactAssetProbeIsAnonymousAndDoesNotFollowRedirects(int status,string location,bool expected)
    {
        var h=new Handler((q,_)=>{Assert.Equal(HttpMethod.Head,q.Method);Assert.Null(q.Headers.Authorization);var response=new HttpResponseMessage((HttpStatusCode)status);if(location.Length>0)response.Headers.Location=new(location);return response;});
        var client=new GitHubAddonClient(new(h),new(){Owner="owner",GitHubToken="fixture-api-token-never-sent-to-assets"});
        Assert.Equal(expected,await client.IsPublicAssetAsync(Source,Published().Stable!.DownloadUrl,Token));Assert.Equal(1,h.Count);
    }
    [Fact] public async Task ManyCachedDownloadsWorkDuringMetadataRateBackoffWithoutRenewingFreshness()
    {
        var f=await Fixture();await f.Service.RefreshOneAsync(Token);var before=(await f.Store.ReadAsync(Token)).Sources.Single();
        await f.Store.UpdateAsync(s=>{s.RetryAt=f.Clock.Current.AddHours(1);return true;},Token);
        for(var i=0;i<12;i++)Assert.Equal("v1",(await f.Service.DownloadAsync(before.Source.Id,"stable",Token)).Version);
        Assert.Equal(1,f.Remote.Calls);Assert.Equal(12,f.Remote.AssetChecks);var after=(await f.Store.ReadAsync(Token)).Sources.Single();Assert.Equal(before.CheckedAt,after.CheckedAt);Assert.Equal(before.PublicUntil,after.PublicUntil);
        f.Clock.Current=f.Clock.Current.AddHours(13);f.Remote.Result=new(false,"",null,null);
        Assert.Equal(404,(await Assert.ThrowsAsync<DemoException>(()=>f.Service.DownloadAsync(before.Source.Id,"stable",Token))).StatusCode);Assert.Equal(2,f.Remote.Calls);
    }
    [Fact] public async Task PagingAndCaseInsensitiveSearchStayBounded()
    {
        var f=await Fixture();await f.Service.RefreshOneAsync(Token);var page=await f.Service.BrowseAsync(new(Search:"EXAMPLE"),Token);Assert.Single(page.Rows);
        Assert.Empty((await f.Service.BrowseAsync(new(Category:"Raid"),Token)).Rows);await Assert.ThrowsAsync<DemoException>(()=>f.Service.BrowseAsync(new(PageSize:10000),Token));
    }
}
