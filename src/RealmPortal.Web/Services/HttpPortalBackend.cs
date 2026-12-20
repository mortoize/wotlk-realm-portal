using System.Net.Http.Json;
using System.Text.Json;
using RealmPortal.Contracts;
namespace RealmPortal.Web.Services;

public sealed partial class HttpPortalBackend(HttpClient http, IConfiguration config) : IPortalBackend, IPortalPayments, IPortalOperations, IPortalSecurity, IPortalPlayerServices, IPortalStore, IPortalStoreEditor,IPortalProfessions, IPortalTrade, IPortalAddons, IPortalCharacterLifecycle, IPortalMigrationEvidence, IPortalAccountMovements
{
    public Task<AdminProfessionStatus> GetAdminProfessionStatusAsync(PortalActor actor,string realm,CancellationToken token=default)=>Send<AdminProfessionStatus>("v1/services/professions/admin?realm="+Uri.EscapeDataString(realm),actor,token:token);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private async Task<T> Send<T>(string route, PortalActor? actor = null, object? payload = null, CancellationToken token = default,string? ownerToken=null)
    {
        using var request = new HttpRequestMessage(payload is null ? HttpMethod.Get : HttpMethod.Post, route);
        request.Headers.Add("X-Portal-Service-Key", config["Backend:ServiceKey"] ?? "local-ui-skeleton-only");
        if(!string.IsNullOrEmpty(ownerToken))request.Headers.Add("X-Portal-Setup-Token",ownerToken);
        if(actor?.SessionToken is {} access)request.Headers.Authorization=new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",access);
        if (actor is not null) { request.Headers.Add("X-Demo-Account", actor.AccountId); request.Headers.Add("X-Demo-Role", actor.IsAdmin ? "admin" : "player"); }
        if(actor?.SecurityOnly==true)request.Headers.Add("X-Demo-Security-Only","true");
        if (payload is not null) request.Content = new StringContent(JsonSerializer.Serialize(payload, payload.GetType(), Json), System.Text.Encoding.UTF8, "application/json");
        using var response = await http.SendAsync(request, token);
        if ((int)response.StatusCode >= 500) throw new HttpRequestException("The dummy Functions service failed.", null, response.StatusCode);
        if (!response.IsSuccessStatusCode)
        {
            var error = "A dummy Functions hibát jelzett.";
            try { using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token)); if (body.RootElement.ValueKind == JsonValueKind.Object && body.RootElement.TryGetProperty("error", out var value) && value.ValueKind == JsonValueKind.String) error = value.GetString() ?? error; }
            catch (JsonException) { }
            throw new DemoException(error, (int)response.StatusCode);
        }
        try { return await response.Content.ReadFromJsonAsync<T>(Json, token) ?? throw new HttpRequestException("Empty Functions response."); }
        catch (JsonException e) { throw new HttpRequestException("Invalid Functions response.", e); }
    }
    public Task<PortalRuntime> GetRuntimeAsync(CancellationToken t=default)=>Send<PortalRuntime>("v1/runtime",token:t);
    public Task<RegistrationResult> RegisterAsync(RegistrationRequest q,CancellationToken t=default)=>Send<RegistrationResult>("v1/auth/register",payload:q,token:t);
    public Task<PortalActor> GetSessionAsync(PortalActor a,CancellationToken t=default)=>Send<PortalActor>("v1/auth/session",a,token:t);
    public async Task RevokeSessionAsync(PortalActor a,CancellationToken t=default)=>_ = await Send<JsonElement>("v1/auth/logout",a,new{},t);
    public Task<DemoLoginResponse> AuthenticateAsync(DemoLoginRequest q, CancellationToken t = default) => Send<DemoLoginResponse>("v1/auth/demo-login", payload: q, token: t);
    public Task<PortalStatus> GetStatusAsync(CancellationToken t = default) => Send<PortalStatus>("v1/status", token: t);
    public Task<RealmProbeResult> ProbeRealmsAsync(PortalActor a, RealmProbeRequest q, CancellationToken t = default) => Send<RealmProbeResult>("v1/realms/check", a, q, t);
    public Task<PortalSnapshot> GetSnapshotAsync(PortalActor a, CancellationToken t = default) => Send<PortalSnapshot>("v1/bootstrap", a, token: t);
    public Task<QuoteInfo> CreateQuoteAsync(PortalActor a, QuoteRequest q, CancellationToken t = default) => Send<QuoteInfo>("v1/quotes", a, q, t);
    public Task<PlayerServiceCatalog> GetPlayerServicesAsync(PortalActor a,string realm,CancellationToken t=default)=>Send<PlayerServiceCatalog>("v1/services?realm="+Uri.EscapeDataString(realm),a,token:t);
    public Task<FastForwardReservationPage> GetFastForwardReservationsAsync(PortalActor a,string realm,string? before=null,CancellationToken t=default)=>Send<FastForwardReservationPage>("v1/services/reservations?realm="+Uri.EscapeDataString(realm)+"&before="+Uri.EscapeDataString(before??""),a,token:t);
    public Task<CommandResult> ExecuteAsync(PortalActor a, CommandRequest q, CancellationToken t = default) => Send<CommandResult>("v1/commands", a, q, t);
    public Task<CharacterInfo[]> SearchCharactersAsync(PortalActor a, string q, string realm, CancellationToken t = default) => Send<CharacterInfo[]>("v1/characters?q=" + Uri.EscapeDataString(q) + "&realm=" + Uri.EscapeDataString(realm), a, token: t);
    public Task<OperationLogPage> GetOperationLogAsync(PortalActor a,OperationLogQuery q,CancellationToken t=default)=>Send<OperationLogPage>("v1/operations?kind="+Uri.EscapeDataString(q.Kind)+"&realm="+Uri.EscapeDataString(q.Realm)+"&search="+Uri.EscapeDataString(q.Search)+"&status="+Uri.EscapeDataString(q.Status)+"&page="+q.Page+"&pageSize="+q.PageSize+"&descending="+q.Descending.ToString().ToLowerInvariant()+"&from="+Uri.EscapeDataString(q.From?.ToString("O")??"")+"&to="+Uri.EscapeDataString(q.To?.ToString("O")??"")+"&actor="+Uri.EscapeDataString(q.Actor)+"&character="+Uri.EscapeDataString(q.Character)+"&targetAccount="+Uri.EscapeDataString(q.TargetAccount),a,token:t);
    public Task<ArmoryPage> GetArmoryAsync(ArmoryQuery q, CancellationToken t = default) => Send<ArmoryPage>("v1/armory?search=" + Uri.EscapeDataString(q.Search) + "&realm=" + Uri.EscapeDataString(q.Realm) + "&class=" + Uri.EscapeDataString(q.Class) + "&faction=" + Uri.EscapeDataString(q.Faction) + "&sort=" + q.Sort + "&descending=" + q.Descending + "&page=" + q.Page + "&pageSize=" + q.PageSize + "&minLevel=" + q.MinLevel + "&maxLevel=" + q.MaxLevel+"&online="+Uri.EscapeDataString(q.Online), token: t);
    public Task<ArmoryCharacter?> GetArmoryCharacterAsync(string realm, string id, CancellationToken t = default) => SendOptional<ArmoryCharacter>("v1/armory/" + Uri.EscapeDataString(realm) + "/" + Uri.EscapeDataString(id), t);
    public Task<ItemInfo?> GetItemAsync(string id, CancellationToken t = default) => SendOptional<ItemInfo>("v1/items/" + Uri.EscapeDataString(id), t);
    public Task<PaymentCatalog> GetPaymentsAsync(PortalActor a,CancellationToken t=default)=>Send<PaymentCatalog>("v1/payments",a,token:t);
    public Task<PaymentOrderInfo> StartPaymentAsync(PortalActor a,StartPaymentRequest q,CancellationToken t=default)=>Send<PaymentOrderInfo>("v1/payments/start",a,q,t);
    public Task<PaymentOrderInfo> RefreshPaymentAsync(PortalActor a,string id,CancellationToken t=default)=>Send<PaymentOrderInfo>("v1/payments/refresh/"+Uri.EscapeDataString(id),a,new{},t);
    public Task<PaymentWebhookResult> ReceivePaymentWebhookAsync(string provider,string body,IReadOnlyDictionary<string,string> headers,CancellationToken t=default)=>Send<PaymentWebhookResult>("v1/payments/webhook/"+Uri.EscapeDataString(provider),payload:new PaymentWebhookEnvelope(body,new(headers)),token:t);
    private async Task<T?> SendOptional<T>(string route, CancellationToken t) where T : class { try { return await Send<T>(route, token: t); } catch (DemoException e) when (e.StatusCode == 404) { return null; } }
}
