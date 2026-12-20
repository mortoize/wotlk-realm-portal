using System.Net;
using System.Text.Json;
using Microsoft.Azure.Functions.Worker.Http;
using RealmPortal.Contracts;
namespace RealmPortal.Functions;

public sealed partial class PortalFunctions
{
    private static async Task<HttpResponseData> TradeRoute(HttpRequestData request, string path, IPortalBackend engine, PortalActor actor, CancellationToken token)
    {
        if (engine is not IPortalTrade trade) throw new DemoException("A Trade ebben a módban nem érhető el.", 501);
        var q = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        int Number(string key, int fallback) => q[key] is null ? fallback : int.TryParse(q[key], out var n) ? n : throw new DemoException("Érvénytelen Trade-szűrés.");
        async Task<T> Body<T>() => await JsonSerializer.DeserializeAsync<T>(request.Body, Json, token) ?? throw new DemoException("Érvénytelen Trade-kérés.");
        if (request.Method == "GET")
        {
            if (path == "trade") return await Reply(request, await trade.GetTradeAsync(actor, new(q["realm"] ?? "", q["search"] ?? "", q["kind"] ?? "all", q["scope"] ?? "market", q["status"] ?? "all", q["sort"] ?? "newest", Number("page", 1), Number("pageSize", 20)), token));
            if (path == "trade/assets") return await Reply(request, await trade.GetTradeAssetsAsync(actor, q["realm"] ?? "", q["character"] ?? "", token));
            if (path == "trade/policy") return await Reply(request, await trade.GetTradePolicyAsync(actor, q["realm"] ?? "", token));
            if (path.StartsWith("trade/listings/", StringComparison.Ordinal)) return await Reply(request, await trade.GetTradeDetailAsync(actor, path[15..], token));
        }
        if (request.Method == "POST")
        {
            if (path == "trade/listings") return await Reply(request, await trade.CreateTradeAsync(actor, await Body<CreateTradeRequest>(), token));
            if (path == "trade/purchase") return await Reply(request, await trade.BuyTradeAsync(actor, await Body<BuyTradeRequest>(), token));
            if (path == "trade/return") return await Reply(request, await trade.ReturnTradeAsync(actor, await Body<ReturnTradeRequest>(), token));
            if (path == "trade/policy") return await Reply(request, await trade.SaveTradePolicyAsync(actor, await Body<TradePolicyRequest>(), token));
        }
        return await Reply(request, new { error = "Not found." }, HttpStatusCode.NotFound);
    }
}
