using System.Net;
using System.Text.Json;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Configuration;
using RealmPortal.Contracts;
using RealmPortal.Native;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using Microsoft.Extensions.Logging;
namespace RealmPortal.Functions;

public sealed partial class PortalFunctions(PortalEngineHost host, PortalAddonHost addons, PortalCharacterLifecycleHost lifecycle, PortalAccountMovementHost movements, IConfiguration config, ILogger<PortalFunctions> logger)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web){RespectNullableAnnotations=true,MaxDepth=32};
    [Function("PortalDummy")]
    public async Task<HttpResponseData> Run([HttpTrigger(AuthorizationLevel.Anonymous, "get", "post", Route = "v1/{*path}")] HttpRequestData request, string path, FunctionContext invocation)
    {
        // HTTP binding data may contain a business field named "token". Read
        // cancellation from the invocation so the host cannot bind that field to it.
        var token=invocation.CancellationToken;
        try
        {
            if (request.Method == "GET" && path == "health") return await Reply(request,host.Mode=="Native"?(object)new { status = "healthy", mode = "native", check = "liveness" }:new{status="healthy",mode="dummy",nativeConnections=false});
            var expected = config["BackendServiceKey"] ?? "";
            if (expected.Length < 16 || !request.Headers.TryGetValues("X-Portal-Service-Key", out var keys) || !keys.Contains(expected, StringComparer.Ordinal)) return await Reply(request, new { error = "Internal service key required." }, HttpStatusCode.Unauthorized);
            if (request.Method == "GET" && (path == "addons" || path.StartsWith("addons/download/", StringComparison.Ordinal))) return await PublicAddonRoute(request, path, token);
            if(path=="setup")
            {
                var owner=request.Headers.TryGetValues("X-Portal-Setup-Token",out var ownerValues)?ownerValues.FirstOrDefault()??"":"";
                if(request.Method=="GET")return await Reply(request,await host.Setup.GetAsync(owner,token));
                var input=await JsonSerializer.DeserializeAsync<SetupCommand>(request.Body,Json,token)??throw new DemoException("Érvénytelen telepítési kérés.");return await Reply(request,await host.Setup.ExecuteAsync(owner,input,token));
            }
            if(path=="security/email"&&request.Method=="POST"){var input=await JsonSerializer.DeserializeAsync<PublicEmailRequest>(request.Body,Json,token)??throw new DemoException("Érvénytelen e-mail-kérés.");return await Reply(request,await host.Security.PublicEmailAsync(input,token));}
            if(path=="runtime"&&request.Method=="GET"&&host.Mode=="Native")
            {
                try{return await Reply(request,await(await host.GetEngineAsync(token)).GetRuntimeAsync(token));}
                catch(Exception e)when(e is MySqlException or DemoException or DbUpdateException){return await Reply(request,new PortalRuntime("native",false,false,[],PortalTitle:host.Native.PortalTitle,SetupRequired:!host.Installation.Read().Complete));}
            }
            var engine=await host.GetEngineAsync(token);
            if(request.Method=="POST"&&path.StartsWith("payments/webhook/",StringComparison.Ordinal))
            {
                if(engine is not IPortalPayments payments)throw new DemoException("Ez a fizetési megoldás még nem érhető el.",501);
                var envelope=await JsonSerializer.DeserializeAsync<PaymentWebhookEnvelope>(request.Body,Json,token)??throw new DemoException("Érvénytelen webhook.");
                return await Reply(request,await payments.ReceivePaymentWebhookAsync(path[17..],envelope.Body,new Dictionary<string,string>(envelope.Headers,StringComparer.OrdinalIgnoreCase),token));
            }
            var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
            if (request.Method == "GET" && path == "runtime") return await Reply(request, await engine.GetRuntimeAsync(token));
            if (request.Method == "GET" && path == "status") return await Reply(request, await engine.GetStatusAsync(token));
            if (request.Method == "POST" && path is "auth/demo-login" or "auth/login")
            {
                var input = await JsonSerializer.DeserializeAsync<DemoLoginRequest>(request.Body, Json, token) ?? throw new DemoException("Login payload required.");
                if(host.Mode=="Dummy")
                {
                    var account=await host.Accounts.FindAsync(input.Account,token);
                    if(account?.Totp is not null)
                    {var restricted=await host.Security.CheckLoginAsync(account.Id.ToString(),input.Code,input.RecoveryCode,token);var login=await engine.AuthenticateAsync(input with{Code="123456"},token);return await Reply(request,login with{Account=login.Account with{SecurityOnly=restricted}});}
                }
                return await Reply(request, await engine.AuthenticateAsync(input, token));
            }
            if (request.Method == "POST" && path == "auth/register")
            {
                var input=await JsonSerializer.DeserializeAsync<RegistrationRequest>(request.Body,Json,token)??throw new DemoException("Registration payload required.");
                return await Reply(request,await engine.RegisterAsync(input,token),HttpStatusCode.Created);
            }
            if (request.Method == "GET" && path == "armory")
            {
                int Number(string key, int fallback) => query[key] is null ? fallback : int.TryParse(query[key], out var n) ? n : throw new DemoException("Érvénytelen Armory-szűrés.");
                return await Reply(request, await engine.GetArmoryAsync(new(query["search"] ?? "", query["realm"] ?? "all", query["class"] ?? "all", query["faction"] ?? "all", query["sort"] ?? "name", bool.TryParse(query["descending"], out var desc) && desc, Number("page", 1), Number("pageSize", 10), Number("minLevel", 1), Number("maxLevel", 80),query["online"]??"all"), token));
            }
            if (request.Method == "GET" && path.StartsWith("armory/")) { var parts = path.Split('/'); var detail = parts.Length == 3 ? await engine.GetArmoryCharacterAsync(parts[1], parts[2], token) : null; return await Reply(request, detail is null ? new { error = "Character not found." } : (object)detail, detail is null ? HttpStatusCode.NotFound : HttpStatusCode.OK); }
            if (request.Method == "GET" && path.StartsWith("items/")) { var item = await engine.GetItemAsync(path[6..], token); return await Reply(request, item is null ? new { error = "Item not found." } : (object)item, item is null ? HttpStatusCode.NotFound : HttpStatusCode.OK); }
            string Header(string name) => request.Headers.TryGetValues(name, out var values) ? values.FirstOrDefault() ?? "" : "";
            PortalActor actor;
            if(engine is NativeBackend native){var authorization=Header("Authorization");actor=await native.ResolveSessionAsync(authorization.StartsWith("Bearer ",StringComparison.Ordinal)?authorization[7..]:null,token);}
            else {var id = Header("X-Demo-Account"); var role = Header("X-Demo-Role"); if (id is not ("101" or "102" or "9001") || role == "admin" && id != "9001") return await Reply(request, new { error = "Invalid demo actor." }, HttpStatusCode.Forbidden); actor = new PortalActor("family-auth", id, id == "9001" ? "SERVERADMIN" : id == "102" ? "FAMILYTEST" : "TESTACCOUNT", role == "admin");}
            if(host.Mode=="Dummy"&&Header("X-Demo-Security-Only")=="true")actor=actor with{SecurityOnly=true};
            if(path=="security"&&request.Method=="GET")return await Reply(request,await host.Security.GetAsync(actor,token));
            if(path=="security/actions"&&request.Method=="POST"){var input=await JsonSerializer.DeserializeAsync<SecurityCommand>(request.Body,Json,token)??throw new DemoException("Érvénytelen biztonsági kérés.");return await Reply(request,await host.Security.ExecuteAsync(actor,input,token));}
            if(actor.SecurityOnly&&path is not ("auth/session" or "auth/logout"))throw new DemoException("Előbb fejezd be a TOTP párosítását.",403);
            if(path=="account-movements"||path.StartsWith("account-movements/",StringComparison.Ordinal))return await AccountMovementRoute(request,path,actor,token);
            if(path.StartsWith("lifecycle/",StringComparison.Ordinal)||path.StartsWith("admin/lifecycle/",StringComparison.Ordinal))return await CharacterLifecycleRoute(request,path,actor,token);
            if(path == "admin/addons") return await AdminAddonRoute(request, engine, actor, token);
            if(path=="trade"||path.StartsWith("trade/",StringComparison.Ordinal))return await TradeRoute(request,path,engine,actor,token);
            if(path=="store"||path=="store/review"||path=="store/sets"||path.StartsWith("store/admin/",StringComparison.Ordinal))
            {
                if(engine is not IPortalStore store)throw new DemoException("A Store ebben a módban még nem érhető el.",501);
                if(request.Method=="GET"&&path is "store" or "store/review" or "store/sets")
                {
                    int? Number(string key)=>query[key] is null?null:int.TryParse(query[key],out var n)?n:throw new DemoException("Érvénytelen Store-szűrés.");
                    bool Boolean(string key)=>query[key] is null?false:bool.TryParse(query[key],out var value)?value:throw new DemoException("Érvénytelen Store-szűrés.");
                    var q=new StoreQuery(query["realm"]??"",query["search"]??"",query["category"]??"all",Number("quality"),query["slot"]??"all",Number("minItemLevel"),Number("maxItemLevel"),Boolean("usable"),query["character"],query["sort"]??"name",Boolean("descending"),Number("page")??1,Number("pageSize")??20,query["state"]??"all",query["taxon"]??"all",query["source"]??"all");
                    if(path=="store/sets"){if(engine is not IPortalStoreEditor editor)throw new DemoException("A szettek még nem érhetők el.",501);return await Reply(request,await editor.GetStoreSetsAsync(actor,q,Boolean("admin"),token));}
                    return path=="store"?await Reply(request,await store.GetStoreAsync(actor,q,token)):await Reply(request,await store.GetStoreReviewAsync(actor,q,token));
                }
                var parts=path.Split('/');
                if(parts.Length==3&&request.Method=="GET")return await Reply(request,await store.GetStoreAdministrationAsync(actor,parts[2],token));
                if(parts.Length==4&&request.Method=="POST")
                {
                    if(parts[3] is "preview" or "set-save" or "set-preview" or "set-delete" or "ff-import")
                    {
                     if(engine is not IPortalStoreEditor editor)throw new DemoException("A Store-szerkesztő még nem érhető el.",501);
                     if(parts[3]=="preview"){var input=await JsonSerializer.DeserializeAsync<StorePolicy>(request.Body,Json,token)??throw new DemoException("Érvénytelen Store-beállítás.");return await Reply(request,await editor.PreviewStorePolicyAsync(actor,parts[2],input,token));}
                     if(parts[3]=="set-preview"){var input=await JsonSerializer.DeserializeAsync<StoreSetDefinition>(request.Body,Json,token)??throw new DemoException("Érvénytelen itemszett.");return await Reply(request,await editor.PreviewStoreSetAsync(actor,parts[2],input,token));}
                     if(parts[3]=="set-save"){var input=await JsonSerializer.DeserializeAsync<StoreSetDefinition>(request.Body,Json,token)??throw new DemoException("Érvénytelen itemszett.");return await Reply(request,await editor.SaveStoreSetAsync(actor,parts[2],input,token));}
                     if(parts[3]=="ff-import"){var input=await JsonSerializer.DeserializeAsync<StoreFfImport>(request.Body,Json,token)??throw new DemoException("Érvénytelen FF-import.");return await Reply(request,await editor.ImportStoreFfAsync(actor,parts[2],input,token));}
                     var deletion=await JsonSerializer.DeserializeAsync<StoreSetDelete>(request.Body,Json,token)??throw new DemoException("Érvénytelen itemszett.");await editor.DeleteStoreSetAsync(actor,parts[2],deletion,token);return await Reply(request,new{deleted=true});
                    }
                    if(parts[3]=="refresh"){var input=await JsonSerializer.DeserializeAsync<StoreRefreshRequest>(request.Body,Json,token)??throw new DemoException("Érvénytelen katalóguskérés.");return await Reply(request,await store.RefreshStoreAsync(actor,parts[2],input.ExpectedRevision,token));}
                    if(parts[3]=="policy"){var input=await JsonSerializer.DeserializeAsync<StorePolicy>(request.Body,Json,token)??throw new DemoException("Érvénytelen Store-beállítás.");return await Reply(request,await store.SaveStorePolicyAsync(actor,parts[2],input,token));}
                    if(parts[3]=="item"){var input=await JsonSerializer.DeserializeAsync<StoreItemUpdate>(request.Body,Json,token)??throw new DemoException("Érvénytelen Store-tétel.");return await Reply(request,await store.SaveStoreItemAsync(actor,parts[2],input,token));}
                }
                throw new DemoException("A Store-művelet nem található.",404);
            }
            if(path=="profile"&&request.Method=="GET")return await Reply(request,await host.Profiles.GetProfileAsync(actor,token));
            if(path=="profile"&&request.Method=="POST"){var input=await JsonSerializer.DeserializeAsync<AccountProfile>(request.Body,Json,token)??throw new DemoException("Érvénytelen profil.");return await Reply(request,await host.Profiles.SaveProfileAsync(actor,input,token));}
            if(path=="security/mail"&&request.Method=="GET")return await Reply(request,await host.Security.GetMailAsync(actor,token));
            if(path=="security/mail/settings"&&request.Method=="POST"){var input=await JsonSerializer.DeserializeAsync<MailSettingsUpdate>(request.Body,Json,token)??throw new DemoException("Érvénytelen levélküldő-beállítás.");return await Reply(request,await host.Security.SaveMailAsync(actor,input,token));}
            if(path=="security/mail/actions"&&request.Method=="POST"){var input=await JsonSerializer.DeserializeAsync<MailAction>(request.Body,Json,token)??throw new DemoException("Érvénytelen levélküldési kérés.");return await Reply(request,await host.Security.MailAsync(actor,input,token));}
            if(path=="payments"||path.StartsWith("payments/",StringComparison.Ordinal))
            {
                if(engine is not IPortalPayments payments)throw new DemoException("Ez a fizetési megoldás még nem érhető el.",501);
                if(request.Method=="GET"&&path=="payments")return await Reply(request,await payments.GetPaymentsAsync(actor,token));
                if(request.Method=="POST"&&path=="payments/start"){var input=await JsonSerializer.DeserializeAsync<StartPaymentRequest>(request.Body,Json,token)??throw new DemoException("Érvénytelen fizetési kérés.");return await Reply(request,await payments.StartPaymentAsync(actor,input,token));}
                if(request.Method=="POST"&&path.StartsWith("payments/refresh/",StringComparison.Ordinal))return await Reply(request,await payments.RefreshPaymentAsync(actor,path[17..],token));
            }
            if(request.Method=="GET"&&path=="auth/session")return await Reply(request,await engine.GetSessionAsync(actor,token));
            if(request.Method=="POST"&&path=="auth/logout"){await engine.RevokeSessionAsync(actor,token);return await Reply(request,new{revoked=true});}
            if (request.Method == "POST" && path == "realms/check")
            {
                var input = await JsonSerializer.DeserializeAsync<RealmProbeRequest>(request.Body, Json, token) ?? throw new DemoException("Realm payload required.");
                return await Reply(request, await engine.ProbeRealmsAsync(actor, input, token));
            }
            if (request.Method == "GET" && path == "bootstrap") return await Reply(request, await engine.GetSnapshotAsync(actor, token));
            if(request.Method=="GET"&&path=="services/professions/admin")
            {
                if(engine is not IPortalProfessions professions)throw new DemoException("Ez a szolgáltatás jelenleg nem érhető el.",501);
                return await Reply(request,await professions.GetAdminProfessionStatusAsync(actor,query["realm"]??"",token));
            }
            if(request.Method=="GET"&&path is "services" or "services/reservations")
            {
                if(engine is not IPortalPlayerServices services)throw new DemoException("Ez a szolgáltatás jelenleg nem érhető el.",501);
                var realm=query["realm"]??"";
                if(path=="services")return await Reply(request,await services.GetPlayerServicesAsync(actor,realm,token));
                return await Reply(request,await services.GetFastForwardReservationsAsync(actor,realm,query["before"],token));
            }
            if(request.Method=="GET"&&path=="operations")
            {
                if(engine is not IPortalOperations operations)throw new DemoException("A műveleti napló ebben a módban nem érhető el.",501);
                int N(string key,int fallback)=>query[key] is null?fallback:int.TryParse(query[key],out var n)?n:throw new DemoException("Érvénytelen naplószűrés.");
                DateTimeOffset? D(string key)=>string.IsNullOrEmpty(query[key])?null:DateTimeOffset.TryParse(query[key],System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.AssumeUniversal,out var d)?d:throw new DemoException("Érvénytelen naplószűrés.");
                return await Reply(request,await operations.GetOperationLogAsync(actor,new(query["kind"]??"operations",query["realm"]??"all",query["search"]??"",query["status"]??"all",N("page",1),N("pageSize",25),query["descending"]!="false",D("from"),D("to"),query["actor"]??"",query["character"]??"",query["targetAccount"]??""),token));
            }
            if (request.Method == "GET" && path == "characters")
            {
                var characterQuery = request.Url.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries).Select(v => v.Split('=', 2)).ToDictionary(v => Uri.UnescapeDataString(v[0]), v => v.Length == 2 ? Uri.UnescapeDataString(v[1]) : "");
                return await Reply(request, await engine.SearchCharactersAsync(actor, characterQuery.GetValueOrDefault("q", ""), characterQuery.GetValueOrDefault("realm", "all"), token));
            }
            if (request.Method == "POST" && path == "quotes") { var input = await JsonSerializer.DeserializeAsync<QuoteRequest>(request.Body, Json, token) ?? throw new DemoException("Quote payload required."); return await Reply(request, await engine.CreateQuoteAsync(actor, input, token)); }
            if (request.Method == "POST" && path == "commands") { var input = await JsonSerializer.DeserializeAsync<CommandRequest>(request.Body, Json, token) ?? throw new DemoException("Command payload required.");return await Reply(request,await engine.ExecuteAsync(actor,input,token)); }
            return await Reply(request, new { error = "Not found." }, HttpStatusCode.NotFound);
        }
        catch (DemoException e) { return await Reply(request, new { error = e.Message }, (HttpStatusCode)e.StatusCode); }
        catch(RealmPortal.Native.Security.MailDeliveryException e){return await Reply(request,new{error=e.Message},e.Status=="failed"?HttpStatusCode.Conflict:HttpStatusCode.ServiceUnavailable);}
        catch(HttpRequestException){return await Reply(request,new{error="A szolgáltatás jelenleg nem érhető el. Próbáld újra később."},HttpStatusCode.ServiceUnavailable);}
        catch(TaskCanceledException){return await Reply(request,new{error="A szolgáltatás jelenleg nem érhető el. Próbáld újra később."},HttpStatusCode.ServiceUnavailable);}
        catch (JsonException) { return await Reply(request, new { error = "Invalid JSON payload." }, HttpStatusCode.BadRequest); }
        catch(System.Security.Cryptography.CryptographicException){return await Reply(request,new{error="A titkosított beállítás nem olvasható. Az üzemeltető ellenőrizze a kulcsot."},HttpStatusCode.ServiceUnavailable);}
        catch(DbUpdateException e){logger.LogWarning(e,"Portal data update failed");return await Reply(request,new{error="A portáladatok mentése nem sikerült. Próbáld újra később."},HttpStatusCode.ServiceUnavailable);}
        catch(MySqlException e){logger.LogWarning(e,"Native database request failed");return await Reply(request,new{error="Az adatbázis jelenleg nem érhető el."},HttpStatusCode.ServiceUnavailable);}
    }
    private static async Task<HttpResponseData> Reply(HttpRequestData request, object value, HttpStatusCode status = HttpStatusCode.OK) { var response = request.CreateResponse(status); response.Headers.Add("Content-Type", "application/json; charset=utf-8"); await response.WriteStringAsync(JsonSerializer.Serialize(value, Json)); return response; }
}
