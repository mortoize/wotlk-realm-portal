using System.Net;
using System.Text.Json;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Configuration;
using RealmPortal.Contracts;
using RealmPortal.Dummy;
namespace RealmPortal.Functions;

public sealed class PortalFunctions(DummyEngine engine, IConfiguration config)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    [Function("PortalDummy")]
    public async Task<HttpResponseData> Run([HttpTrigger(AuthorizationLevel.Anonymous, "get", "post", Route = "v1/{*path}")] HttpRequestData request, string path, CancellationToken token)
    {
        try
        {
            if (request.Method == "GET" && path == "health") return await Reply(request, new { status = "healthy", mode = "dummy", nativeConnections = false });
            var expected = config["BackendServiceKey"] ?? "";
            if (expected.Length < 16 || !request.Headers.TryGetValues("X-Portal-Service-Key", out var keys) || !keys.Contains(expected, StringComparer.Ordinal)) return await Reply(request, new { error = "Internal service key required." }, HttpStatusCode.Unauthorized);
            if (request.Method == "GET" && path == "armory") return await Reply(request, await engine.GetArmoryAsync(token));
            string Header(string name) => request.Headers.TryGetValues(name, out var values) ? values.FirstOrDefault() ?? "" : "";
            var id = Header("X-Demo-Account"); var role = Header("X-Demo-Role"); if (id is not ("101" or "102" or "9001") || role == "admin" && id != "9001") return await Reply(request, new { error = "Invalid demo actor." }, HttpStatusCode.Forbidden);
            var actor = new PortalActor("family-auth", id, id == "9001" ? "SERVERADMIN" : id == "102" ? "FAMILYTEST" : "TESTACCOUNT", role == "admin");
            if (request.Method == "GET" && path == "bootstrap") return await Reply(request, await engine.GetSnapshotAsync(actor, token));
            if (request.Method == "GET" && path == "characters")
            {
                var query = request.Url.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries).Select(v => v.Split('=', 2)).ToDictionary(v => Uri.UnescapeDataString(v[0]), v => v.Length == 2 ? Uri.UnescapeDataString(v[1]) : "");
                return await Reply(request, await engine.SearchCharactersAsync(actor, query.GetValueOrDefault("q", ""), query.GetValueOrDefault("realm", "all"), token));
            }
            if (request.Method == "POST" && path == "quotes") { var input = await JsonSerializer.DeserializeAsync<QuoteRequest>(request.Body, Json, token) ?? throw new DemoException("Quote payload required."); return await Reply(request, await engine.CreateQuoteAsync(actor, input, token)); }
            if (request.Method == "POST" && path == "commands") { var input = await JsonSerializer.DeserializeAsync<CommandRequest>(request.Body, Json, token) ?? throw new DemoException("Command payload required."); return await Reply(request, await engine.ExecuteAsync(actor, input, token)); }
            return await Reply(request, new { error = "Not found." }, HttpStatusCode.NotFound);
        }
        catch (DemoException e) { return await Reply(request, new { error = e.Message }, (HttpStatusCode)e.StatusCode); }
        catch (JsonException) { return await Reply(request, new { error = "Invalid JSON payload." }, HttpStatusCode.BadRequest); }
    }
    private static async Task<HttpResponseData> Reply(HttpRequestData request, object value, HttpStatusCode status = HttpStatusCode.OK) { var response = request.CreateResponse(status); response.Headers.Add("Content-Type", "application/json; charset=utf-8"); await response.WriteStringAsync(JsonSerializer.Serialize(value, Json)); return response; }
}
