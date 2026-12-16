using System.Collections.Concurrent;
using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using MySqlConnector;
using RealmPortal.Contracts;
namespace RealmPortal.Native;

public sealed partial class NativeBackend
{
    private sealed record AdminPreview(PortalActor Actor,QuoteInfo Quote,CharacterInfo? Character,string TargetAccount,string Context="");
    private readonly ConcurrentDictionary<string,AdminPreview> previews=new();
    private readonly ConcurrentDictionary<string,SemaphoreSlim> characterLocks=new();
    private readonly SemaphoreSlim commandGate=new(1,1);
    private static DemoException NotConnected()=>new("Ez a szolgáltatás jelenleg nem érhető el.",501);
    private async Task<bool> GlobalAdmin(PortalActor actor,CancellationToken token)
    {
        if(!actor.IsAdmin)return false;
        await using var connection=await Open(token);await using var query=new MySqlCommand($"SELECT EXISTS(SELECT 1 FROM {auth}.account_access WHERE id=@id AND RealmID=-1 AND gmlevel>=@minimum)",connection);
        query.Parameters.AddWithValue("@id",actor.AccountId);query.Parameters.AddWithValue("@minimum",options.MinimumGmLevel);return Convert.ToBoolean(await query.ExecuteScalarAsync(token),CultureInfo.InvariantCulture);
    }
    private async Task<NativeRealm> AdminRealm(PortalActor actor,string? id,CancellationToken token)
    {
        if(!options.EnableAdminActions)throw NotConnected();
        return(await AdminRealms(actor,token)).FirstOrDefault(r=>r.Id.ToString(CultureInfo.InvariantCulture)==id)??throw new DemoException("Ehhez a realmhez nincs adminjog.",403);
    }
    private async Task<CharacterInfo> AdminCharacter(PortalActor actor,string realmId,string? id,CancellationToken token)
    {
        var realm=await AdminRealm(actor,realmId,token);
        if(!uint.TryParse(id,NumberStyles.None,CultureInfo.InvariantCulture,out var guid)||guid==0)throw new DemoException("Pontos célkarakter szükséges.");
        return(await Characters(realm," AND c.guid=@guid","c.guid",1,p=>p.AddWithValue("@guid",guid),token)).FirstOrDefault()?.Private??throw new DemoException("A karakter nem található.",404);
    }
    private Uri SoapEndpoint(NativeRealm realm,RealmSettings setting)
    {
        var allowed=options.AllowedSoapHosts.Concat(options.Realms.Select(r=>r.Host)).Concat(options.Realms.Where(r=>r.SoapHost.Length>0).Select(r=>r.SoapHost));
        if(!allowed.Contains(setting.SoapHost,StringComparer.OrdinalIgnoreCase)||setting.SoapPort!=realm.SoapPort)throw new DemoException("Ez a kapcsolati cím nincs engedélyezve.");
        return new UriBuilder("http",setting.SoapHost,setting.SoapPort).Uri;
    }
    private async Task<string> Soap(NativeRealm realm,string command,CancellationToken token)
    {
        var state=await portalState.ReadConfiguration(token);var setting=state.Settings.Realms.First(r=>r.Id==realm.Id.ToString(CultureInfo.InvariantCulture));
        var password=state.Secrets.TryGetValue(setting.Id,out var protectedValue)?portalState.Unprotect(protectedValue):realm.SoapPassword;
        if(string.IsNullOrEmpty(setting.Username)||password.Length==0)throw new DemoException("A realm kapcsolata még nincs beállítva.",503);
        return await soap.Execute(SoapEndpoint(realm,setting),setting.Username,password,command,token);
    }
    public async Task<RealmProbeResult> ProbeRealmsAsync(PortalActor actor,RealmProbeRequest request,CancellationToken token=default)
    {
        actor=await GetSessionAsync(actor,token);var allowed=await AdminRealms(actor,token);var results=new List<RealmInfo>();
        if(request.Realms is null||request.Realms.Length>20)throw new DemoException("Érvénytelen realmlista.");
        foreach(var setting in request.Realms)
        {
            var realm=allowed.FirstOrDefault(r=>r.Id.ToString(CultureInfo.InvariantCulture)==setting.Id)??throw new DemoException("Ehhez a realmhez nincs adminjog.",403);
            SoapEndpoint(realm,setting);
            try{await Soap(realm,"server info",token);results.Add(new(setting.Id,setting.Name,true));}
            catch(Exception e)when(e is HttpRequestException or TaskCanceledException or DemoException){token.ThrowIfCancellationRequested();results.Add(new(setting.Id,setting.Name,false));}
        }
        return new(results.All(r=>r.Online)?"A kapcsolatpróba sikeres.":"Egy vagy több realm nem érhető el. Ellenőrizd a kapcsolatot és a hitelesítést.",true,results.ToArray());
    }
    public async Task<QuoteInfo> CreateQuoteAsync(PortalActor actor,QuoteRequest request,CancellationToken token=default)
    {
        actor=await GetSessionAsync(actor,token);
        if(request.Kind!="admin-character")return playerServices is not null?await playerServices.QuoteAsync(actor,request,token):throw NotConnected();
        var realm=await AdminRealm(actor,request.RealmId,token);
        if(request.Kind!="admin-character"||request.AdminAction is not {} action)throw NotConnected();
        if((action.Reason?.Length??0)>500)throw new DemoException("Az indok legfeljebb 500 karakter lehet.");
        action=action with{Reason=action.Reason?.Trim()??""};request=request with{AdminAction=action};
        CharacterInfo? character=null;var targetAccount="";string target,description;var details=new List<string>();var professionContext="";ProfessionQuoteDetails? professionDetails=null;
        if(action.Action is "profession" or "recipes")
        {
            character=await AdminCharacter(actor,request.RealmId,request.CharacterId,token);
            var settings=(await portalState.ReadConfiguration(token)).Settings;
            var preview=await PreviewProfession(actor,request with{Kind=action.Action},realm,settings,character,true,token);
            target=character.Name;description=preview.Quote.Name;details.AddRange(preview.Quote.Details.Take(1));
            professionDetails=preview.Quote.Profession;professionContext=preview.Context;request=request with{Profession=preview.Quote.Request.Profession};
        }
        else if(action.Action=="ff"&&request.FastForward is {Mode:"prepare"} preparation)
        {
            targetAccount=WotlkCredentials.AccountName(action.TargetAccount);var account=await Account(uint.TryParse(targetAccount,out _)?"a.id":"a.username",targetAccount,token)??throw new DemoException("Az account nem található.",404);targetAccount=account.Name;
            if(account.Banned)throw new DemoException("Tiltott accountra nem készíthető foglalás.");
            NativeAdminCommands.FastForward(targetAccount,preparation,false,"preview-validation");
            target=targetAccount;description="FastForward · új karakter foglalása";
            details.Add("A következő megfelelő új karakter első belépésekor kerül feldolgozásra.");
            details.Add($"{preparation.Level} · {preparation.Gear} · {preparation.Spec}");
        }
        else
        {
            character=await AdminCharacter(actor,request.RealmId,request.CharacterId,token);target=character.Name;
            if(action.Action=="ff")
            {
                var f=request.FastForward??throw new DemoException("FastForward-profil szükséges.");
                CharacterActionRules.Validate("ff",character,f.Mode);
                if(f.Mode!="apply"||f.ClassKey!=character.ClassKey||f.Level<character.Level||character.IsBot)throw new DemoException("A FastForward-profil nem alkalmazható erre a karakterre.");
                var reply=await Soap(realm,NativeAdminCommands.FastForward(target,f,true,"preview-validation"),token);using var json=FastForwardReply(reply);
                var plan=json.RootElement;
                details.Add($"{f.Level} · {f.Gear} · {f.Spec}");
                if(plan.TryGetProperty("items",out var items))details.Add($"{items.GetArrayLength()} felszerelési hely");
                if(plan.TryGetProperty("talents",out var talents))details.Add($"{talents.GetArrayLength()} talentbeállítás");
                description="FastForward LVLUP";
            }
            else
            {
                NativeAdminCommands.Action(action.Action,target,action.Level,action.Action=="unstuck"&&character.Homebind is null?Capital(character.Capital):null);
                CharacterActionRules.Validate(action.Action,character);
                description=ActionName(action.Action);details.Add(action.Action=="level"?$"{character.Level} → {action.Level}":action.Action=="unstuck"?character.Homebind??character.Capital:"A következő belépéskor választható ki a módosítás.");
            }
            details.Add($"{character.Name} · {character.Level} · {CatalogRules.Classes[character.ClassKey]}");
        }
        foreach(var old in previews.Where(p=>p.Value.Quote.ExpiresAt<=time.GetUtcNow()).Select(p=>p.Key))previews.TryRemove(old,out _);
        if(previews.Count>=1000)throw new DemoException("Túl sok függő előnézet. Próbáld újra később.",503);
        var id=Guid.NewGuid().ToString("N");var quote=new QuoteInfo(id,"admin-character",description,request.RealmId,character?.Id,target,character?.Revision??1,"0",time.GetUtcNow().AddMinutes(5),details.ToArray(),request,professionDetails);
        previews[id]=new(actor,quote,character,targetAccount,professionContext);return quote;
    }
    private static string Capital(string name)=>name switch{"Thunder Bluff"=>"ThunderBluff","Silvermoon"=>"SilvermoonCity","Exodar"=>"TheExodar",_=>name};
    private static string ActionName(string action)=>action switch{"rename"=>"Névváltoztatás","customize"=>"Kinézetmódosítás","race"=>"Fajváltás","faction"=>"Frakcióváltás","level"=>"GM-szintbeállítás","unstuck"=>"Unstuck","kick"=>"Kapcsolat bontása","revive"=>"Feltámasztás",_=>action};
    private static JsonDocument FastForwardReply(string response,bool allowFailed=false)
    {
        var start=response.IndexOf('{');var end=response.LastIndexOf('}');if(start<0||end<start)throw new DemoException("A FastForward válasza nem értelmezhető. Ellenőrizd a műveleti naplót.",503);
        var json=JsonDocument.Parse(response[start..(end+1)]);
        if(json.RootElement.TryGetProperty("ok",out var ok)&&ok.ValueKind==JsonValueKind.False&&!allowFailed){var message=json.RootElement.TryGetProperty("error",out var detail)?detail.ToString():"A FastForward elutasította a kérést.";json.Dispose();throw new DemoException(message,422);}
        return json;
    }
    private static void Amount(string value){if(value is null||value.Length is <1 or >60||value.Any(c=>c<'0'||c>'9')||!BigInteger.TryParse(value,out _))throw new DemoException("Nem negatív egész SHARD-érték szükséges.");}
    private void ValidateSettings(AdminSettings settings)
    {
        WelcomeRules.Validate(settings.Welcome);AdminPolicyRules.Validate(settings.Policies);PaymentRules.Validate(settings.Payments);ProfessionPolicyRules.Validate(settings.Professions);
        if(settings.Professions?.Configured==true&&(settings.Policies?.ProfessionTargetSkill is not (null or 450)||settings.Policies?.IncludeDiscoveryRecipes==false))
            throw new DemoException("A natív profession konfiguráció 450/450 célt és teljes all recipe módot igényel.");
        if(settings.Realms is null||settings.Prices is null||settings.Services is null||settings.Providers is null||settings.Realms.Any(r=>r is null)||settings.Providers.Any(p=>p is null)||settings.Realms.Length!=options.Realms.Length||settings.Realms.Select(r=>r.Id).Distinct().Count()!=settings.Realms.Length||settings.PortalTitle is null||settings.PortalTitle.Trim().Length is <1 or >100||settings.PortalTitle.Any(char.IsControl)||settings.Theme is not ("dalaran" or "icecrown" or "chronicle")||settings.ClaimExpiry is not ("server-day" or "accumulate")||settings.ListingHours is not (24 or 48 or 72)||settings.ThemeManifest is null||settings.ThemeManifest.Length>8192)throw new DemoException("Érvénytelen portálbeállítás.");
        foreach(var realm in settings.Realms){var configured=Realm(realm.Id)??throw new DemoException("A realm nincs előkészítve.");SoapEndpoint(configured,realm);if(string.IsNullOrWhiteSpace(realm.Name)||realm.Name.Length>80||realm.Username is null||realm.Username.Length>17||realm.Name.Any(char.IsControl))throw new DemoException("Érvénytelen realmbeállítás.");}
        foreach(var value in settings.Prices.Values)Amount(value);Amount(settings.TradeFee);
        ServicePricing.Validate(settings.Prices,settings.Services);
        if(settings.Providers.Length!=9||settings.Providers.Select(p=>p.Id).Distinct().Count()!=9||settings.Providers.Any(p=>!new[]{"dummy","paypal","stripe","mollie","barion","simplepay","revolut","viva","adyen"}.Contains(p.Id)||p.Id is not ("dummy" or "paypal" or "stripe")&&p.Enabled))throw new DemoException("Ez a fizetési megoldás még nem aktiválható.");
        if(settings.Providers.Any(p=>p.Environment is not ("sandbox" or "live")||p.ClientId is null||p.ClientId.Length>256||p.ClientId.Any(char.IsControl)||p.WebhookId is null||p.WebhookId.Length>128||p.WebhookId.Any(char.IsControl)))throw new DemoException("Érvénytelen providerbeállítás.");
    }
    public async Task<CommandResult> ExecuteAsync(PortalActor actor,CommandRequest request,CancellationToken token=default)
    {
        await commandGate.WaitAsync(token);
        try{return await ExecuteCore(actor,request,token);}
        finally{commandGate.Release();}
    }
    private async Task<CommandResult> ExecuteCore(PortalActor actor,CommandRequest request,CancellationToken token)
    {
        actor=await GetSessionAsync(actor,token);
        if(request.Operation is DemoOperation.ConfirmQuote or DemoOperation.RefreshServiceOrder or DemoOperation.CancelServiceOrder)
        {
            if(playerServices is null)throw NotConnected();
            var message=await playerServices.ExecuteAsync(actor,request,token);return new(message,await GetSnapshotAsync(actor,token));
        }
        if(request.Operation==DemoOperation.SettleServiceOrder)
        {
            if(playerServices is null)throw NotConnected();
            var realms=await AdminRealms(actor,token);var message=await playerServices.SettleAsync(actor,request,realms.Select(r=>r.Id.ToString(CultureInfo.InvariantCulture)).ToArray(),token);return new(message,await GetSnapshotAsync(actor,token));
        }
        if(!options.EnableAdminActions)throw NotConnected();
        if(request.Operation==DemoOperation.Unstuck)return await PlayerUnstuck(actor,request,token);
        if(!actor.IsAdmin)throw new DemoException("Adminjog szükséges.",403);
        NativeAdminCommands.RequestKey(request.RequestId);var scope=await AdminRealms(actor,token);var global=await GlobalAdmin(actor,token);
        var state=await portalState.Read(token);var key=actor.AccountId+":"+request.RequestId;var hash=NativeRequestFingerprint.Hash(request);
        if(state.Receipts.TryGetValue(key,out var previous))
        {
            if(previous.Hash!=hash)throw new DemoException("Azonos kérésazonosítóhoz eltérő tartalom tartozik.",409);
            if(previous.RealmId!="global"&&!scope.Any(r=>r.Id.ToString(CultureInfo.InvariantCulture)==previous.RealmId)||previous.RealmId=="global"&&!global)throw new DemoException("A művelethez nincs jogosultság.",403);
            return new(previous.Message,await GetSnapshotAsync(actor,token));
        }
        if(request.Operation is DemoOperation.ResolveOrder or DemoOperation.CancelNativeOperation)
        {
            var operationKey=request.Value??"";if(!state.Receipts.TryGetValue(operationKey,out var original)||original.NativeJobId is null)throw new DemoException("Ez a művelet nem kérdezhető le automatikusan.",409);
            if(original.Action=="AdminProfession")
            {
                var targetRealm=await AdminRealm(actor,original.RealmId,token);
                var outcome=await InspectAdminProfession(targetRealm,original,request.Operation==DemoOperation.CancelNativeOperation,token);
                await SaveAdminProfessionOutcome(operationKey,original,outcome,actor.Name,token);
                return new(AdminProfessionMessage(outcome.Status),await GetSnapshotAsync(actor,token));
            }
            if(request.Operation==DemoOperation.CancelNativeOperation)throw new DemoException("Ez a művelet itt nem törölhető.",409);
            var realm=await AdminRealm(actor,original.RealmId,token);var reply=await Soap(realm,"ff status "+NativeAdminCommands.FastForwardReference(original.NativeJobId)+" --format json",token);using var json=FastForwardReply(reply,true);
            var root=json.RootElement.TryGetProperty("job",out var job)?job:json.RootElement;
            var status=root.TryGetProperty("status",out var nativeStatus)?nativeStatus.GetString()??original.Status:original.Status;
            if(status is not ("reserved" or "queued" or "applying" or "relocating" or "completed" or "failed" or "cancelled" or "expired"))status="unknown";
            var message=NativeAdminCommands.FastForwardResult(status);
            await portalState.Update(doc=>doc.Receipts[operationKey]=original with{Status=status,Message=message},token);return new(message,await GetSnapshotAsync(actor,token));
        }
        if(request.Operation is DemoOperation.SaveSettings or DemoOperation.ValidateTheme or DemoOperation.ActivateTheme or DemoOperation.SaveSupportNote)
        {
            if(!global)throw new DemoException("A portálbeállításokhoz globális GM-jog szükséges.",403);
            var message="A beállítások mentve.";var settings=request.Operation==DemoOperation.SaveSettings?request.Settings:null;
            if(request.Credentials is {Length:>0}&&request.Operation!=DemoOperation.SaveSettings)throw new DemoException("A hitelesítés csak realmbeállítással menthető.");
            if(request.ProviderCredentials is {} providerCredentials&&(providerCredentials.Length>8||providerCredentials.Any(c=>c is null)||providerCredentials.Select(c=>c.ProviderId).Distinct().Count()!=providerCredentials.Length))throw new DemoException("Érvénytelen providerhitelesítés.");
            if(request.ProviderCredentials is {Length:>0}&&request.Operation!=DemoOperation.SaveSettings)throw new DemoException("A hitelesítés csak providerbeállítással menthető.");
            if(request.Operation==DemoOperation.SaveSettings){if(settings is null)throw new DemoException("Beállítás szükséges.");ValidateSettings(settings);}
            if(request.Operation is DemoOperation.ValidateTheme or DemoOperation.ActivateTheme)
            {try{using var manifest=JsonDocument.Parse(request.Value??"");if(manifest.RootElement.GetProperty("schemaVersion").GetInt32()!=1||manifest.RootElement.GetProperty("kind").GetString()!="theme"||manifest.RootElement.GetProperty("extends").GetString() is not ("dalaran" or "icecrown" or "chronicle"))throw new DemoException("Érvénytelen theme-manifest.");}catch(Exception e)when(e is JsonException or KeyNotFoundException or InvalidOperationException){throw new DemoException("Érvénytelen theme-manifest.");}message=request.Operation==DemoOperation.ValidateTheme?"A theme-manifest érvényes.":"Az arculati beállítás mentve.";}
            if(request.Operation==DemoOperation.SaveSupportNote&&(string.IsNullOrWhiteSpace(request.Value)||request.Value.Length>2000))throw new DemoException("A megjegyzés 1–2000 karakter lehet.");
            await portalState.Update(doc=>
            {
                if(doc.Receipts.TryGetValue(key,out var duplicate)){if(duplicate.Hash!=hash)throw new DemoException("Eltérő ismételt kérés.",409);return;}
                if(settings is not null){if(settings.Revision!=doc.Settings.Revision)throw new DemoException("Másik admin módosította a beállításokat. Frissítsd az oldalt.",409);doc.Settings=settings with{Prices=ServicePricing.Complete(settings.Prices),Services=ServicePricing.CompleteServices(settings.Services),Revision=settings.Revision+1,PortalTitle=settings.PortalTitle.Trim()};}
                foreach(var credential in request.Credentials??[]){if(Realm(credential.RealmId) is null||credential.Password is null||credential.Password.Length is <1 or >16)throw new DemoException("Érvénytelen realmhitelesítés.");doc.Secrets[credential.RealmId]=portalState.Protect(credential.Password);}
                foreach(var credential in request.ProviderCredentials??[])
                {
                    if(credential is null||!doc.Settings.Providers.Any(p=>p.Id==credential.ProviderId&&p.Id!="dummy")||credential.Secret is null||credential.Secret.Length>4096||credential.Clear&&credential.Secret.Length>0||credential.WebhookSecret is null||credential.WebhookSecret.Length>4096||credential.ClearWebhook&&credential.WebhookSecret.Length>0)throw new DemoException("Érvénytelen providerhitelesítés.");
                    var secretKey="provider:"+credential.ProviderId;
                    if(credential.Clear)doc.Secrets.Remove(secretKey);else if(credential.Secret.Length>0)doc.Secrets[secretKey]=portalState.Protect(credential.Secret);
                    var webhookKey="webhook:"+credential.ProviderId;if(credential.ClearWebhook)doc.Secrets.Remove(webhookKey);else if(credential.WebhookSecret.Length>0)doc.Secrets[webhookKey]=portalState.Protect(credential.WebhookSecret);
                }
                foreach(var provider in doc.Settings.Providers.Where(p=>p.Enabled&&p.Id!="dummy"))
                {
                    if(!doc.Secrets.ContainsKey("provider:"+provider.Id)||provider.Id=="paypal"&&(string.IsNullOrEmpty(provider.ClientId)||string.IsNullOrEmpty(provider.WebhookId))||provider.Id=="stripe"&&!doc.Secrets.ContainsKey("webhook:"+provider.Id))throw new DemoException("Az engedélyezéshez provider- és webhookhitelesítés szükséges.");
                    if(provider.Id=="stripe"){var value=portalState.Unprotect(doc.Secrets["provider:stripe"]);var prefix=provider.Environment=="live"?"_live_":"_test_";if(!(value.StartsWith("sk"+prefix,StringComparison.Ordinal)||value.StartsWith("rk"+prefix,StringComparison.Ordinal))||!portalState.Unprotect(doc.Secrets["webhook:stripe"]).StartsWith("whsec_",StringComparison.Ordinal))throw new DemoException("A Stripe kulcs nem egyezik a kiválasztott környezettel.");}
                }
                if(request.Operation==DemoOperation.ActivateTheme)doc.Settings=doc.Settings with{ThemeManifest=request.Value!,Revision=doc.Settings.Revision+1};
                doc.Audit.Add(new("global",new(actor.Name,request.Operation.ToString(),request.Operation==DemoOperation.SaveSupportNote?request.Value!:request.Reason??"Portálbeállítás",message,time.GetUtcNow())));
                doc.Receipts[key]=new(actor.AccountId,request.RequestId,hash,"global",null,request.Operation.ToString(),request.Reason??"","succeeded",message,time.GetUtcNow());
            },token);
            return new(message,await GetSnapshotAsync(actor,token));
        }
        if(request.Operation!=DemoOperation.CharacterAction)throw NotConnected();
        var realmTarget=await AdminRealm(actor,request.RealmId,token);
        if(request.QuoteId is null||!previews.TryGetValue(request.QuoteId,out var preview)||preview.Actor.AccountId!=actor.AccountId||preview.Quote.ExpiresAt<=time.GetUtcNow()||preview.Quote.RealmId!=request.RealmId)throw new DemoException("Az előnézet lejárt. Készíts újat.",409);
        var gate=characterLocks.GetOrAdd(request.RealmId+":"+(preview.Character?.Id??preview.TargetAccount),_=>new(1,1));await gate.WaitAsync(token);
        try
        {
            state=await portalState.Read(token);if(state.Receipts.TryGetValue(key,out previous)){if(previous.Hash!=hash)throw new DemoException("Eltérő ismételt kérés.",409);return new(previous.Message,await GetSnapshotAsync(actor,token));}
            var action=preview.Quote.Request.AdminAction!;var current=preview.Character is null?null:await AdminCharacter(actor,preview.Quote.RealmId,preview.Character.Id,token);
            if(current is not null&&current.Revision!=preview.Character!.Revision)throw new DemoException("A célkarakter állapota megváltozott. Készíts új előnézetet.",409);
            if(preview.Context.Length>0)return await ExecuteAdminProfession(actor,request,preview,realmTarget,current!,key,hash,token);
            CharacterActionRules.Validate(action.Action,current,preview.Quote.Request.FastForward?.Mode);
            var jobId=action.Action=="ff"?"portal-"+Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(actor.AccountId+":"+request.RequestId)))[..40]:null;
            var command=action.Action=="ff"?NativeAdminCommands.FastForward(current?.Name??preview.TargetAccount,preview.Quote.Request.FastForward!,false,jobId!):NativeAdminCommands.Action(action.Action,current!.Name,action.Level,action.Action=="unstuck"&&current.Homebind is null?Capital(current.Capital):null);
            var receipt=new NativeReceipt(actor.AccountId,request.RequestId,hash,preview.Quote.RealmId,current?.Id,preview.Quote.Name,action.Reason,"unknown","A művelet eredménye ellenőrzést igényel; ne indítsd új azonosítóval.",time.GetUtcNow(),jobId);
            await portalState.Update(doc=>doc.Receipts[key]=receipt,token);
            previews.TryRemove(preview.Quote.Id,out _);
            var moved=false;
            try
            {
                var response=await Soap(realmTarget,command,token);if(action.Action=="unstuck")moved=true;var status="accepted";var message="A realm elfogadta a műveletet.";
                if(action.Action=="unstuck"&&current is {IsDead:true,ResurrectionPending:false}){await Soap(realmTarget,NativeAdminCommands.Action("revive",current.Name),token);message="A karakter visszakerült a célhelyre. A feltámasztás a következő belépéskor teljesül.";}
                if(action.Action=="ff"){using var json=FastForwardReply(response);status=json.RootElement.TryGetProperty("status",out var nativeState)?nativeState.GetString()??"queued":"queued";message=status is "completed" or "complete"?"A FastForward művelet befejeződött.":"A FastForward kérés rögzítve. Az állapot a műveleti naplóban követhető.";}
                receipt=receipt with{Status=status,Message=message};
            }
            catch(DemoException e)when(e.StatusCode<500){receipt=receipt with{Status=moved?"partial":"failed",Message=moved?"A teleportálás sikerült, a feltámasztást ellenőrizni kell.":e.Message};}
            catch(Exception e)when(e is HttpRequestException or TaskCanceledException or JsonException or System.Xml.XmlException or DemoException){/* Preserve uncertain outcome; never resend an unsafe command. */}
            await portalState.Update(doc=>{doc.Receipts[key]=receipt;doc.Audit.Add(new(receipt.RealmId,new(actor.Name,receipt.Action,receipt.Reason,receipt.Message,time.GetUtcNow())));},CancellationToken.None);
            return new(receipt.Message,await GetSnapshotAsync(actor,token));
        }
        finally{gate.Release();}
    }
}
