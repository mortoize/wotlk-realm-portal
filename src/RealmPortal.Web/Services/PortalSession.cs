using System.Security.Claims;
using System.Numerics;
using RealmPortal.Contracts;
namespace RealmPortal.Web.Services;

public sealed class PortalSession(IPortalBackend backend, ILogger<PortalSession> logger, PortalRuntimeState runtime)
{
    public PortalSnapshot? Data { get; private set; }
    public AccountProfile? Profile {get;private set;}
    public void UpdateProfile(AccountProfile value){Profile=value;Changed?.Invoke();}
    public PortalActor? Actor { get; private set; }
    public bool IsNative=>Data?.Runtime?.NativeConnections==true||Actor?.SessionToken is not null;
    public string RealmId { get; private set; } = "lady";
    public string? CharacterId { get; private set; }
    public string Theme { get; set; } = "dalaran";
    private long quoteGeneration;
    public QuoteInfo? Quote { get; private set; }
    public string Message { get; private set; } = "";
    public bool Error { get; private set; }
    public bool Busy { get; private set; }
    public bool AuthenticationRequired { get; private set; }
    public void RequireAuthentication(){AuthenticationRequired=true;Data=null;quoteGeneration++;Quote=null;Pending=null;Error=true;Message="A munkamenet lejárt. Jelentkezz be újra.";Changed?.Invoke();}
    public CommandRequest? Pending { get; private set; }
    public event Action? Changed;
    public CharacterInfo? Selected => Data?.Characters.FirstOrDefault(c => c.Id == CharacterId && c.RealmId == RealmId);
    public IReadOnlyList<CharacterInfo> OwnCharacters => Data?.Characters.Where(c => c.RealmId == RealmId).ToArray() ?? [];
    public string Format(string amount) => BigInteger.Parse(amount).ToString("N0", System.Globalization.CultureInfo.CurrentCulture);
    public async Task InitializeAsync(ClaimsPrincipal user)
    {
        if (Actor is not null) return;
        if (user.Identity?.IsAuthenticated != true) return;
        Actor = new(user.FindFirstValue("AuthDomainId")??"", user.FindFirstValue("AccountId") ?? "", user.Identity.Name ?? "", user.IsInRole("Admin"),user.FindFirstValue("BackendSession")); await RefreshAsync();
        if(Data is not null&&backend is IPortalProfiles profiles)
        {
            try{UpdateProfile(await profiles.GetProfileAsync(Actor));}
            catch(Exception e)when(e is DemoException or HttpRequestException or TaskCanceledException){logger.LogWarning("Profile summary unavailable; showing WotLK account identity.");}
        }
    }
    private void Update(PortalSnapshot snapshot) { AuthenticationRequired=false; if (Data is null) Theme = snapshot.DefaultTheme; Data = snapshot; if(snapshot.Runtime is {} current)runtime.Apply(current); if (!snapshot.Realms.Any(r => r.Id == RealmId)) RealmId = snapshot.Realms.FirstOrDefault()?.Id ?? "lady"; if (!snapshot.Characters.Any(c => c.Id == CharacterId && c.RealmId == RealmId)) CharacterId = snapshot.Characters.FirstOrDefault(c => c.RealmId == RealmId)?.Id; }
    public async Task<bool> RefreshCharacterStatesAsync(CancellationToken token){if(Actor is null||Busy||Data is null)return false;try{var snapshot=await backend.GetSnapshotAsync(Actor,token);Data=Data with{Characters=snapshot.Characters,PlayerServices=snapshot.PlayerServices};if(IsNative&&Quote is {CharacterId:not null} q&&snapshot.Characters.FirstOrDefault(c=>c.RealmId==q.RealmId&&c.Id==q.CharacterId)?.Revision!=q.Revision){quoteGeneration++;Quote=null;Message="A célkarakter állapota megváltozott. Ellenőrizd újra.";}Changed?.Invoke();return true;}catch(DemoException e)when(e.StatusCode==401){RequireAuthentication();return false;}catch(Exception e)when(e is HttpRequestException or TaskCanceledException or DemoException){return false;}}
    public async Task RefreshAsync() { if (Actor is null || Busy) return; Busy = true; try { Update(await backend.GetSnapshotAsync(Actor)); Error = false; Message = ""; } catch (Exception e) when (e is HttpRequestException or TaskCanceledException or DemoException) { logger.LogWarning(e, "Functions snapshot unavailable"); Error = true; Message = Actor.SessionToken is not null?"A szolgáltatás jelenleg nem érhető el. Próbáld újra később.":"A dummy Functions nem érhető el. Próbáld újra később."; if(e is DemoException{StatusCode:401})RequireAuthentication(); } finally { Busy = false; Changed?.Invoke(); } }
    public void SelectRealm(string realm) { if (Data?.Realms.Any(r => r.Id == realm) != true) return; RealmId = realm; CharacterId = Data.Characters.FirstOrDefault(c => c.RealmId == realm)?.Id; quoteGeneration++; Quote = null; Changed?.Invoke(); }
    public void SelectCharacter(string? id) { if (Data?.Characters.Any(c => c.Id == id && c.RealmId == RealmId) != true) return; CharacterId = id; quoteGeneration++; Quote = null; Changed?.Invoke(); }
    public void ClearQuote() { quoteGeneration++; Quote = null; QuoteLoading=false; Changed?.Invoke(); }
    public bool QuoteLoading{get;private set;}
    public async Task CreateQuoteAsync(QuoteRequest request,CancellationToken token=default,bool automatic=false)
    {
        if(Actor is null||Busy)return;
        var generation=++quoteGeneration;Quote=null;if(!automatic)Busy=true;else QuoteLoading=true;Error=false;Message="";Changed?.Invoke();
        try
        {
            var candidate=await backend.CreateQuoteAsync(Actor,request,token);
            if(generation!=quoteGeneration)return;
            if(IsNative&&candidate.Kind!="admin-character"&&candidate.CharacterId is not null&&Data?.Characters.FirstOrDefault(c=>c.Id==candidate.CharacterId&&c.RealmId==candidate.RealmId)?.Revision!=candidate.Revision)
            {Error=true;Message="A célkarakter állapota megváltozott. Ellenőrizd újra.";return;}
            Quote=candidate;Message=request.Kind=="admin-character"?"Ellenőrizd a célkaraktert és a műveletet.":"Ellenőrizd a célt, a csomagot és a teljes árat.";
        }
        catch(DemoException e){if(e.StatusCode==401)RequireAuthentication();else if(generation==quoteGeneration){Error=true;Message=e.Message;}}
        catch(Exception e)when(e is HttpRequestException or TaskCanceledException)
        {logger.LogWarning(e,"Functions quote unavailable");if(generation==quoteGeneration){Error=true;Message="A szolgáltatás jelenleg nem érhető el. Próbáld újra később.";}}
        finally{if(!automatic)Busy=false;else if(generation==quoteGeneration)QuoteLoading=false;Changed?.Invoke();}
    }
    public Task<bool> CommandAsync(DemoOperation operation, string? value = null, string? amount = null, string? character = null, string? quote = null, string? reason = null, int? level = null, FastForwardOptions? ff = null, AdminSettings? settings = null, int? expectedRevision = null, RealmCredentialUpdate[]? credentials=null, ProviderCredentialUpdate[]? providerCredentials=null) => RunAsync(new(Guid.NewGuid().ToString("N"), operation, RealmId, character, value, quote, amount, reason, level, ff, settings, expectedRevision, credentials, providerCredentials));
    public async Task<bool> RunAsync(CommandRequest request)
    {
        if (Actor is null || Busy) return false; if (Pending is not null && Pending.RequestId != request.RequestId) { Message = "Előbb az előző kérés eredményét kell újrapróbálni az eredeti azonosítóval."; Error = true; Changed?.Invoke(); return false; }
        Pending = request; Busy = true; Error = false; Message = ""; Changed?.Invoke();
        try { var result = await backend.ExecuteAsync(Actor, request); Update(result.Snapshot); Message = result.Message; Pending = null; if (request.Operation == DemoOperation.ConfirmQuote) Quote = null; return true; }
        catch (DemoException e) { Error = true; Message = e.Message; Pending = null; if(e.StatusCode==401)RequireAuthentication(); return false; }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { logger.LogWarning(e, "Functions command outcome unknown"); Error = true; Message = "A válasz nem ismert. Újrapróbáláskor ugyanazt a kérésazonosítót használjuk."; return false; }
        finally { Busy = false; Changed?.Invoke(); }
    }
    public async Task RetryAsync() { if (Pending is { } pending) await RunAsync(pending); else await RefreshAsync(); }
    public Task<CharacterInfo[]> SearchAsync(string query, string realm, CancellationToken token) => Actor is null ? Task.FromResult(Array.Empty<CharacterInfo>()) : backend.SearchCharactersAsync(Actor, query, realm, token);
}
