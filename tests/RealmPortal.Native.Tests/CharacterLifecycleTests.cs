using System.Net;
using System.Net.Http.Headers;
using System.Text;
using RealmPortal.Contracts;
using RealmPortal.Native.Lifecycle;
using Xunit;

namespace RealmPortal.Native.Tests;

public sealed class CharacterLifecycleTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    internal static readonly PortalActor Player = new("lc-test", "68701", "SOURCEOWNER", false), Other = new("lc-test", "68702", "OTHER", false), Admin = new("lc-test", "68703", "ADMIN", true);
    internal const string SourceJson = """{"name":"Sourcehero","realm":"Icecrown","level":"80","race":"Human","class":"Paladin","gender":"Male","equipment":[{"item":"50730","name":"Glorenzelg, High-Blade of the Silver Hand"}],"professions":[{"name":"Blacksmithing","skill":"436"}]}""";
    internal sealed class SourceReader : IMigrationSourceReader
    {
        public int Calls;
        public Task<MigrationSource> Read(string realm, string name, CancellationToken token) { Interlocked.Increment(ref Calls); return Task.FromResult(WarmaneSourceClient.Parse(Encoding.UTF8.GetBytes(SourceJson.Replace("Sourcehero", name)), realm, name, DateTimeOffset.UtcNow)); }
    }
    internal sealed class DeletedReader : IDeletedCharacterReader
    {
        public int Calls;
        internal static DeletedCharacter Row(string realm) => new("401", realm, "Oldhero", Player.AccountId, Player.Name, 80, "Paladin", DateTimeOffset.UtcNow.AddDays(-1));
        public Task<(DeletedCharacter[] Rows, int Total)> Read(DeletedCharacterQuery query, CancellationToken token) { Calls++; return Task.FromResult((new[] { Row(query.Realm) }, 1)); }
        public Task<DeletedCharacter?> Find(string realm, string guid, CancellationToken token) { Calls++; return Task.FromResult<DeletedCharacter?>(guid == "401" ? Row(realm) : null); }
    }
    internal static CharacterLifecycleService Service(ILifecycleStore store, SourceReader source, DeletedReader? deleted = null) => new(store, source, deleted ?? new(), (actor, realm, admin, token) => {
        token.ThrowIfCancellationRequested();
        if (realm != "lifecycle-test" || admin && !actor.IsAdmin) throw new DemoException("Denied", 403);
        return Task.CompletedTask;
    }, TimeProvider.System);
    internal static LifecyclePolicyUpdate Enabled(string request = "policy") => new(request, new("lifecycle-test", MigrationEnabled: true, SourceRealms: ["Icecrown"]));

    [Fact] public async Task DisabledDiscoveryDoesNotCallSourceAndPlayerCannotChangePolicy()
    {
        var source = new SourceReader(); var service = Service(new MemoryLifecycleStore(), source);
        Assert.False((await service.GetLifecycleOptionsAsync(Player, "lifecycle-test", Token)).Policy.MigrationEnabled);
        Assert.Equal(403, (await Assert.ThrowsAsync<DemoException>(() => service.SaveLifecyclePolicyAsync(Player, Enabled(), Token))).StatusCode);
        await Assert.ThrowsAsync<DemoException>(() => service.CreateMigrationDraftAsync(Player, new("draft", "lifecycle-test", "Icecrown", "Sourcehero"), Token));
        Assert.Equal(0, source.Calls);
    }
    [Fact] public async Task DiscoveryReplayCannotChangeOwnerSourceOrGrantCharactersAndQuotaPreventsAnotherFetch()
    {
        var source = new SourceReader(); var service = Service(new MemoryLifecycleStore(), source);
        await service.SaveLifecyclePolicyAsync(Admin, Enabled(), Token);
        var request = new MigrationDraftRequest("draft", "lifecycle-test", "Icecrown", "Sourcehero");
        var row = await service.CreateMigrationDraftAsync(Player, request, Token);
        Assert.Equal(row.Id, (await service.CreateMigrationDraftAsync(Player, request with { SourceName = "sourcehero" }, Token)).Id);
        Assert.False(row.CanSubmit); Assert.Null(row.TargetCharacterId); Assert.Equal("verification-pending", row.Status); Assert.Equal(436, Assert.Single(row.Source.Professions).Skill);
        await Assert.ThrowsAsync<DemoException>(() => service.CreateMigrationDraftAsync(Player, request with { SourceName = "Otherhero" }, Token));
        await Assert.ThrowsAsync<DemoException>(() => service.CreateMigrationDraftAsync(Player, request with { RequestId = "second" }, Token)); Assert.Equal(1, source.Calls);
        Assert.Empty((await service.GetMigrationRequestsAsync(Other, new("lifecycle-test"), token: Token)).Rows);
        Assert.Equal(404, (await Assert.ThrowsAsync<DemoException>(() => service.ExecuteMigrationActionAsync(Other, new(row.Id, "cancel"), Token))).StatusCode);
        var cancelled = await service.ExecuteMigrationActionAsync(Player, new(row.Id, "cancel"), Token);
        var repeat = await service.ExecuteMigrationActionAsync(Player, new(row.Id, "cancel"), Token);
        Assert.Equal(cancelled.UpdatedAt, repeat.UpdatedAt); Assert.Equal(cancelled.Id, repeat.Id);
        Assert.Equal("cancelled", cancelled.Status);
        await Assert.ThrowsAsync<DemoException>(() => service.ExecuteMigrationActionAsync(Player, new(row.Id, "submit"), Token));
    }
    [Fact] public async Task DeletedCharactersAndPreviewsRequireCurrentRealmGmAndNeverPromiseRestore()
    {
        var reader = new DeletedReader(); var service = Service(new MemoryLifecycleStore(), new(), reader);
        await Assert.ThrowsAsync<DemoException>(() => service.GetDeletedCharactersAsync(Player, new("lifecycle-test"), Token)); Assert.Equal(0, reader.Calls);
        var page = await service.GetDeletedCharactersAsync(Admin, new("lifecycle-test"), Token); Assert.Single(page.Rows); Assert.False(page.Readiness.RestoreExecution);
        var preview = await service.PreviewCharacterRestoreAsync(Admin, new("lifecycle-test", "401"), Token); Assert.False(preview.CanRestore); Assert.NotEmpty(preview.Blockers); Assert.Equal(Player.AccountId, preview.Character.OriginalAccountId);
        await Assert.ThrowsAsync<DemoException>(() => service.PreviewCharacterRestoreAsync(Admin, new("lifecycle-test", "401 OR 1=1"), Token));
        await Assert.ThrowsAsync<DemoException>(() => service.PreviewCharacterRestoreAsync(Admin, new("lifecycle-test", "402"), Token));
        await Assert.ThrowsAsync<DemoException>(() => service.GetDeletedCharactersAsync(Admin, new("other"), Token));
    }
    [Theory]
    [InlineData("\"level\":\"80\"", "\"level\":\"81\"")]
    [InlineData("\"realm\":\"Icecrown\"", "\"realm\":\"Blackrock\"")]
    [InlineData("\"item\":\"50730\"", "\"item\":\"0\"")]
    [InlineData("\"class\":\"Paladin\"", "\"class\":\"Monk\"")]
    public void InvalidProviderDataNeverBecomesACanonicalSource(string old, string replacement)
    { Assert.Throws<DemoException>(() => WarmaneSourceClient.Parse(Encoding.UTF8.GetBytes(SourceJson.Replace(old, replacement)), "Icecrown", "Sourcehero", DateTimeOffset.UtcNow)); }
    private sealed class Clock : TimeProvider { public DateTimeOffset Now = DateTimeOffset.UtcNow; public override DateTimeOffset GetUtcNow() => Now; }
    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    { public int Calls; protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) { Calls++; return Task.FromResult(respond(request)); } }
    [Fact] public async Task ProviderCacheAndRateBackoffDoNotRetryOrFollowPlayerUrls()
    {
        var clock = new Clock(); var limited = false;
        var handler = new Handler(request => {
            Assert.Equal("armory.warmane.com", request.RequestUri!.Host); Assert.Equal("https", request.RequestUri.Scheme); Assert.Null(request.Headers.Authorization);
            if (!limited) return new(HttpStatusCode.OK) { Content = new StringContent(SourceJson) };
            var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests); response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromMinutes(10)); return response;
        });
        var client = new WarmaneSourceClient(new HttpClient(handler), clock);
        await client.Read("Icecrown", "Sourcehero", Token); await client.Read("Icecrown", "sourcehero", Token); Assert.Equal(1, handler.Calls);
        limited = true; clock.Now += TimeSpan.FromMinutes(3);
        await Assert.ThrowsAsync<DemoException>(() => client.Read("Icecrown", "Sourcehero", Token));
        clock.Now += TimeSpan.FromMinutes(6); await Assert.ThrowsAsync<DemoException>(() => client.Read("Icecrown", "Sourcehero", Token)); Assert.Equal(2, handler.Calls);
        await Assert.ThrowsAsync<DemoException>(() => client.Read("Icecrown", "https://bad", Token)); Assert.Equal(2, handler.Calls);
    }
    [Theory] [InlineData("{\"error\":\"123\"}")] [InlineData("<html>challenge</html>")]
    public async Task Provider200ErrorsAndHtmlBackOffInsteadOfCreatingEmptyCharacters(string body)
    {
        var handler = new Handler(_ => new(HttpStatusCode.OK) { Content = new StringContent(body) });
        var client = new WarmaneSourceClient(new HttpClient(handler), TimeProvider.System);
        await Assert.ThrowsAsync<DemoException>(() => client.Read("Icecrown", "Sourcehero", Token));
        await Assert.ThrowsAsync<DemoException>(() => client.Read("Icecrown", "Otherhero", Token)); Assert.Equal(1, handler.Calls);
    }
}
