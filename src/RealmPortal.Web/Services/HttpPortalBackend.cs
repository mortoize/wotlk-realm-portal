using System.Net.Http.Json;
using System.Text.Json;
using RealmPortal.Contracts;
using RealmPortal.Dummy;
namespace RealmPortal.Web.Services;

public sealed class HttpPortalBackend(HttpClient http, IConfiguration config) : IPortalBackend
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private async Task<T> Send<T>(string route, PortalActor? actor = null, object? payload = null, CancellationToken token = default)
    {
        using var request = new HttpRequestMessage(payload is null ? HttpMethod.Get : HttpMethod.Post, route);
        request.Headers.Add("X-Portal-Service-Key", config["Backend:ServiceKey"] ?? "local-ui-skeleton-only");
        if (actor is not null) { request.Headers.Add("X-Demo-Account", actor.AccountId); request.Headers.Add("X-Demo-Role", actor.IsAdmin ? "admin" : "player"); }
        if (payload is not null) request.Content = new StringContent(JsonSerializer.Serialize(payload, payload.GetType(), Json), System.Text.Encoding.UTF8, "application/json");
        using var response = await http.SendAsync(request, token);
        if (!response.IsSuccessStatusCode) { var body = await response.Content.ReadAsStringAsync(token); string error; try { error = JsonDocument.Parse(body).RootElement.GetProperty("error").GetString() ?? "Backend hiba."; } catch (JsonException) { error = "A dummy Functions hibát jelzett."; } throw new DemoException(error, (int)response.StatusCode); }
        return await response.Content.ReadFromJsonAsync<T>(Json, token) ?? throw new HttpRequestException("Üres Functions-válasz.");
    }
    public Task<PortalSnapshot> GetSnapshotAsync(PortalActor a, CancellationToken t = default) => Send<PortalSnapshot>("v1/bootstrap", a, token: t);
    public Task<QuoteInfo> CreateQuoteAsync(PortalActor a, QuoteRequest q, CancellationToken t = default) => Send<QuoteInfo>("v1/quotes", a, q, t);
    public Task<CommandResult> ExecuteAsync(PortalActor a, CommandRequest q, CancellationToken t = default) => Send<CommandResult>("v1/commands", a, q, t);
    public Task<CharacterInfo[]> SearchCharactersAsync(PortalActor a, string q, string realm, CancellationToken t = default) => Send<CharacterInfo[]>("v1/characters?q=" + Uri.EscapeDataString(q) + "&realm=" + Uri.EscapeDataString(realm), a, token: t);
    public Task<ArmoryPage> GetArmoryAsync(ArmoryQuery q, CancellationToken t = default) => Send<ArmoryPage>("v1/armory?search=" + Uri.EscapeDataString(q.Search) + "&realm=" + Uri.EscapeDataString(q.Realm) + "&class=" + Uri.EscapeDataString(q.Class) + "&faction=" + Uri.EscapeDataString(q.Faction) + "&sort=" + q.Sort + "&descending=" + q.Descending + "&page=" + q.Page + "&pageSize=" + q.PageSize + "&minLevel=" + q.MinLevel + "&maxLevel=" + q.MaxLevel, token: t);
    public Task<ArmoryCharacter?> GetArmoryCharacterAsync(string realm, string id, CancellationToken t = default) => SendOptional<ArmoryCharacter>("v1/armory/" + Uri.EscapeDataString(realm) + "/" + Uri.EscapeDataString(id), t);
    public Task<ItemInfo?> GetItemAsync(string id, CancellationToken t = default) => SendOptional<ItemInfo>("v1/items/" + Uri.EscapeDataString(id), t);
    private async Task<T?> SendOptional<T>(string route, CancellationToken t) where T : class { try { return await Send<T>(route, token: t); } catch (DemoException e) when (e.StatusCode == 404) { return null; } }
}
