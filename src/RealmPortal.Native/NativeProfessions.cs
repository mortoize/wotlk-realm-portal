using System.Globalization;
using System.Text.Json;
using RealmPortal.Contracts;
using RealmPortal.Native.Persistence;
using RealmPortal.Native.Professions;
namespace RealmPortal.Native;

public sealed partial class NativeBackend:IPortalProfessions
{
    private readonly ProfessionCatalogCache professionCatalogCache;
    private Task<NativeProfessionCatalog> ProfessionCatalog(NativeRealm realm,CancellationToken token)=>professionCatalogCache.GetAsync((uint)realm.Id,async current=>
    {
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(current);timeout.CancelAfter(TimeSpan.FromSeconds(5));
        using var response=ProfessionContract.Document(await Soap(realm,"profession capabilities --format json",timeout.Token));
        return ProfessionContract.Catalog(response.RootElement,(uint)realm.Id);
    },token);
    private static ProfessionCatalogInfo ProfessionUnavailable(string realm)=>new(realm,false,"A profession szolgáltatás most nem érhető el.",[],[]);
    private async Task<ProfessionCatalogInfo> PublicProfessionCatalog(NativeRealm realm,AdminSettings settings,CancellationToken token)
    {
        try{return(await ProfessionCatalog(realm,token)).Public(realm.Id.ToString(CultureInfo.InvariantCulture),settings);}
        catch(Exception e)when(e is HttpRequestException or OperationCanceledException or DemoException or InvalidDataException or JsonException or InvalidOperationException)
        {token.ThrowIfCancellationRequested();return ProfessionUnavailable(realm.Id.ToString(CultureInfo.InvariantCulture));}
    }
    public async Task<AdminProfessionStatus> GetAdminProfessionStatusAsync(PortalActor actor,string realm,CancellationToken token=default)
    {
        actor=await GetSessionAsync(actor,token);var native=await AdminRealm(actor,realm,token);
        var settings=(await portalState.ReadConfiguration(token)).Settings;
        try
        {
            var catalog=await ProfessionCatalog(native,token);
            return new(new(realm,catalog.Ready,catalog.Ready?"":"A profession szolgáltatás most nem érhető el.",catalog.Professions,["trainer","all"]),catalog.ApiVersion,catalog.ModuleVersion,catalog.CatalogRevision,catalog.Enabled,catalog.DatabaseReady,catalog.CatalogReady);
        }
        catch(Exception e)when(e is HttpRequestException or OperationCanceledException or DemoException or InvalidDataException or JsonException or InvalidOperationException)
        {token.ThrowIfCancellationRequested();return new(ProfessionUnavailable(realm),0,"","",false,false,false);}
    }
    private async Task<string> ProfessionPrincipal(NativeRealm realm,CancellationToken token)
    {
        var settings=(await portalState.ReadConfiguration(token)).Settings;
        var username=settings.Realms.Single(r=>r.Id==realm.Id.ToString(CultureInfo.InvariantCulture)).Username;
        var account=await Account("a.username",username,token)??throw new DemoException("A realm kapcsolata még nincs beállítva.",503);
        return account.Id.ToString(CultureInfo.InvariantCulture);
    }
    private async Task<ServicePreview> PreviewProfession(PortalActor actor,QuoteRequest request,NativeRealm realm,
        AdminSettings settings,CharacterInfo character,bool admin,CancellationToken token)
    {
        if(request.Kind is not ("profession" or "recipes")||request.Profession is not {} input||input.Rank!=450||
           request.ProductId is not null||request.FastForward is not null||!admin&&request.AdminAction is not null)
            throw new DemoException("Érvénytelen profession kérés.");
        if(character.IsBot||character.PendingServiceFlags!=0)throw new DemoException("A karakter jelenlegi állapota nem engedi ezt a műveletet.",409);
        if(!admin&&(settings.Professions?.Configured!=true||!settings.Services.GetValueOrDefault(request.Kind)))
            throw new DemoException("A profession szolgáltatást az admin még nem állította be.",409);
        var catalog=await ProfessionCatalog(realm,token);
        if(!catalog.Ready)throw new DemoException("A profession szolgáltatás most nem érhető el.",503);
        var key=ProfessionPolicyRules.Canonical(input.Key);
        var allowed=catalog.Public(request.RealmId,settings);
        var definition=(admin?catalog.Professions:allowed.Professions).SingleOrDefault(p=>p.Key==key)??throw new DemoException("Ez a profession nem rendelhető.",409);
        var profile=input with{Key=key,Specialization=string.IsNullOrEmpty(input.Specialization)?null:input.Specialization};
        if(!admin&&!allowed.RecipeModes.Contains(profile.Recipes))throw new DemoException("Ez a recipe mód nem rendelhető.",409);
        var operation=request.Kind=="profession"?"boost":"recipes-all";
        var guid=uint.Parse(character.Id,CultureInfo.InvariantCulture);var owner=uint.Parse(character.AccountId,CultureInfo.InvariantCulture);
        var command=ProfessionCommands.Submit(operation,guid,owner,profile,definition,true);
        using var response=ProfessionContract.Document(await Soap(realm,command,token));
        var plan=ProfessionContract.Preview(response.RootElement,(uint)realm.Id,guid,owner,definition.SkillId,catalog.CatalogRevision);
        if(!plan.HasChanges)throw new DemoException("A karakter már rendelkezik a kiválasztott csomag tartalmával.",409);
        if(operation=="recipes-all"&&plan.PlannedRecipes.Length==0)throw new DemoException("Ehhez a professionhöz nincs hiányzó kompatibilis recipe.",409);
        ProfessionSpellChange Spell(int id,string reason="")=>new(id,dbc.Armory.Spells.GetValueOrDefault((uint)id)?.Name??"Spell "+id,reason);
        var details=new ProfessionQuoteDetails(definition.Name,plan.BeforeSkill,plan.AfterSkill,plan.AfterMax,profile.Recipes,profile.Specialization,
            plan.PlannedRecipes.Length,plan.PlannedRecipes.Select(id=>Spell(id)).ToArray(),plan.Excluded.Select(x=>Spell(x.SpellId,x.Reason)).ToArray());
        var normalized=request with{Profession=profile};
        var quote=new QuoteInfo("",request.Kind,PlayerServices.Name(request.Kind),request.RealmId,character.Id,character.Name,character.Revision,
            admin?"0":ProfessionContract.Price(operation,plan,settings.Prices),DateTimeOffset.MinValue,
            ["A profession szolgáltatás a következő normál játékosbelépéskor teljesül.","A SHARD csak igazolt teljesítéskor kerül levonásra."],normalized,details);
        var context=new ProfessionContext(await ProfessionPrincipal(realm,token),operation,profile,definition,plan);
        return new(quote,JsonSerializer.Serialize(context,ProfessionContract.Json),settings.Revision,"character:"+request.RealmId+":"+character.Id);
    }
    private static ProfessionContext ReadProfessionContext(string value)=>JsonSerializer.Deserialize<ProfessionContext>(value,ProfessionContract.Json)??throw new InvalidDataException("Missing profession context.");
    private async Task<ServiceOutcome> DispatchProfession(NativeRealm realm,PortalServiceOrderRow order,string context,CancellationToken token)
    {
        var frozen=ReadProfessionContext(context);
        if(await ProfessionPrincipal(realm,token)!=frozen.Principal)
            return new("failed","A rendelés feltételei megváltoztak; nem indult művelet. A SHARD-foglalás felszabadult.",CanCancel:false);
        var p=frozen.Plan;
        using var response=ProfessionContract.Document(await Soap(realm,
            ProfessionCommands.Submit(frozen.Operation,p.CharacterGuid,p.AccountId,frozen.Profile,frozen.Definition,false,order.NativeRequestId,p.PlanHash),token));
        return ProfessionContract.Receipt(response.RootElement,order,frozen);
    }
    private async Task<ServiceOutcome> InspectProfession(NativeRealm realm,PortalServiceOrderRow order,string context,bool cancel,CancellationToken token)
    {
        var frozen=ReadProfessionContext(context);
        if(await ProfessionPrincipal(realm,token)!=frozen.Principal)
            return new("unknown","A rendelés adminellenőrzést igényel. A SHARD-foglalás megmaradt.",CanCancel:false);
        using var response=ProfessionContract.Document(await Soap(realm,ProfessionCommands.Inspect(order.NativeRequestId,cancel),token));
        return ProfessionContract.Receipt(response.RootElement,order,frozen);
    }
}
