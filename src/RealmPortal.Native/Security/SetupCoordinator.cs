using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using RealmPortal.Contracts;
using RealmPortal.Native.Persistence;

namespace RealmPortal.Native.Security;

public sealed class SetupCoordinator(InstallationSettings installation,Func<NativeOptions> native,Func<PortalDataOptions> data,ISecurityStore store,IGameSecurityStore accounts,AccountSecurityService security,TimeProvider time,string mode,Action configurationChanged)
{
    private DateTimeOffset Now=>time.GetUtcNow();
    private bool Authorized(string owner)=>installation.Authorize(owner,Now);
    private PortalDbContext Context()=>new(new DbContextOptionsBuilder<PortalDbContext>().UseMySql(data().ConnectionString,new MySqlServerVersion(Version.Parse(data().ServerVersion))).Options);
    public async Task<SetupStatus> GetAsync(string owner,CancellationToken token=default)
    {
        var saved=installation.Read();if(!Authorized(owner))return new(false,saved.Complete,mode,[],NextStep:saved.Complete?"complete":"owner");
        var checks=new List<SetupCheck>();bool own=false,game=false;bool? hasAdmin=null;
        if(mode=="Dummy"){checks.Add(new("database","ready","Bemutató mód: a biztonsági adatok memóriában vannak."));own=true;game=true;hasAdmin=await accounts.HasHumanAdminAsync(token);}
        else
        {
            try{data().Validate(native());await using var db=Context();await db.SecurityDocuments.AnyAsync(token);own=true;checks.Add(new("database","ready","A portál saját adatbázisa és sémája elérhető."));}
            catch(Exception e)when(e is MySqlException or InvalidOperationException or ArgumentException){checks.Add(new("database",string.IsNullOrEmpty(data().ConnectionString)?"missing":"unavailable","Állítsd be a portál adatbázisát, majd ellenőrizd a kapcsolatot és a sémát."));}
            try{hasAdmin=await accounts.HasHumanAdminAsync(token);game=true;checks.Add(new("wotlk","ready","A WotLK auth adatbázis elérhető."));}
            catch(Exception e)when(e is MySqlException or InvalidOperationException or ArgumentException){checks.Add(new("wotlk",string.IsNullOrEmpty(native().ConnectionString)?"missing":"unavailable","Állítsd be és ellenőrizd a WotLK auth kapcsolatot."));}
            var realms=native().Realms;checks.Add(new("realms",realms.Length>0?"ready":"missing",realms.Length>0?"A realm-kapcsolatok meg vannak adva.":"Adj hozzá legalább egy realmet."));
        }
        checks.Add(new("admin",hasAdmin==true?"ready":game?"missing":"unavailable",hasAdmin==true?"Már létezik emberi, globális GM-account.":game?"Hozd létre és védd TOTP-vel az első admint.":"Az admin létezése még nem ellenőrizhető."));
        if(game)
        {
            bool? keyReady=null;try{keyReady=await accounts.IsFactorConfigurationValidAsync(token);}catch(MySqlException){}
            checks.Insert(checks.Count-1,new("totp-key",keyReady==true?"ready":keyReady is null?"unavailable":"missing",keyReady==true?"A TOTP-kulcstárolás egyezik az auth adatbázissal.":"A TOTP master key nem egyezik az auth adatbázissal. Az üzemeltető ellenőrizze a beállítást."));
        }
        if(own)
        {
            var d=await store.ReadAsync(token);var protectedAdmin=game&&d.SetupAdminId.Length>0?await accounts.FindIdAsync(d.SetupAdminId,token):null;
            checks.Add(new("protection",protectedAdmin is{GlobalAdmin:true,Totp:not null}&&protectedAdmin.CredentialFingerprint==d.SetupAdminFingerprint?"ready":"missing","Igazold egy TOTP-védett admin hozzáférését."));
            checks.Add(new("mail",d.Mail.Provider is "disabled" or "dummy"?"optional":"ready",d.Mail.Provider is "disabled" or "dummy"?"Valódi levélküldő később is beállítható.":"A levélküldő beállításai mentve; tesztlevéllel ellenőrizhetők.",false));
            checks.Add(new("address",string.IsNullOrEmpty(d.Mail.PublicBaseUrl)?"missing":"ready","Add meg a portál publikus címét."));
        }
        var next=checks.FirstOrDefault(x=>x.Required&&x.State!="ready")?.Key??"complete";return new(true,saved.Complete,mode,checks.ToArray(),hasAdmin,next);
    }
    private sealed record Bootstrap(string Name,string Salt,string Verifier,string Email,string Secret,string Factor="",string[]? Recovery=null,long Step=-1);
    public async Task<SetupResult> ExecuteAsync(string owner,SetupCommand q,CancellationToken token=default)
    {
        if(!Authorized(owner))throw new DemoException("Érvényes telepítési kulcs szükséges.",403);
        switch(q.Action)
        {
            case "connections":
                if(mode=="Dummy")break;
                var existingNative=native();var existingData=data();
                var nextNative=JsonSerializer.Deserialize<NativeOptions>(JsonSerializer.Serialize(existingNative))!;var nextData=JsonSerializer.Deserialize<PortalDataOptions>(JsonSerializer.Serialize(existingData))!;
                if(q.PortalConnection.Length>0)nextData.ConnectionString=q.PortalConnection;if(q.NativeConnection.Length>0)nextNative.ConnectionString=q.NativeConnection;
                nextNative.AuthDatabase=q.AuthDatabase;nextNative.AuthDomainId=q.AuthDomainId;if(q.NativeMasterKey.Length>0)nextNative.TotpMasterSecret=q.NativeMasterKey;
                if(q.PortalSecretsKey.Length>0)nextNative.SecretsKey=q.PortalSecretsKey;
                if(q.Realms is{Length:>0})nextNative.Realms=q.Realms.Select(r=>new NativeRealm{Id=r.Id,Host=r.Host,Port=r.Port,CharacterDatabase=r.CharacterDatabase,WorldDatabase=r.WorldDatabase,SoapHost=r.SoapHost,SoapPort=r.SoapPort,SoapUsername=r.SoapUsername,SoapPassword=r.SoapPassword}).ToArray();
                nextData.Validate(nextNative);NativeOptions.Identifier(nextNative.AuthDatabase);if(nextNative.TotpMasterSecret.Length>32||nextNative.TotpMasterSecret.Any(c=>!Uri.IsHexDigit(c)))throw new DemoException("Érvénytelen natív TOTP master key.");
                // Verify both endpoints before persisting a candidate; no broad SQL grants are created here.
                await using(var c=new MySqlConnection(nextData.ConnectionString)){await c.OpenAsync(token);}
                await using(var c=new MySqlConnection(nextNative.ConnectionString)){await c.OpenAsync(token);await using var probe=new MySqlCommand("SELECT id FROM "+NativeOptions.Identifier(nextNative.AuthDatabase)+".account LIMIT 1",c);await probe.ExecuteScalarAsync(token);}
                string? previousSecret=null;
                try{await using var db=new PortalDbContext(new DbContextOptionsBuilder<PortalDbContext>().UseMySql(nextData.ConnectionString,new MySqlServerVersion(Version.Parse(nextData.ServerVersion))).Options);previousSecret=await db.Secrets.AsNoTracking().Select(x=>x.Ciphertext).FirstOrDefaultAsync(token);}
                catch(MySqlException e)when(e.Number==1146){}
                if(nextNative.SecretsKey.Length==0){if(!string.IsNullOrEmpty(previousSecret))throw new DemoException("A meglévő portáladatokhoz állítsd helyre az eredeti portál-titkosítási kulcsot.",409);nextNative.SecretsKey=SecurityProtector.RandomToken();}
                if(nextNative.SecretsKey.Length!=64||nextNative.SecretsKey.Any(c=>!Uri.IsHexDigit(c)))throw new DemoException("A portál titkosítási kulcsa 64 hexadecimális karakter legyen.");
                if(!string.IsNullOrEmpty(previousSecret))try{new NativePortalState(nextNative,new MySqlPortalDocumentStore(nextNative,nextData)).Unprotect(previousSecret);}catch(CryptographicException){throw new DemoException("A megadott kulcs nem nyitja a meglévő portáladatokat.",409);}
                installation.Update(v=>{v.Native=nextNative;v.Data=nextData;});configurationChanged();break;
            case "initialize":
                if(mode!="Dummy"){await using var db=Context();await db.Database.MigrateAsync(token);}await store.ReadAsync(token);break;
            case "admin-begin":
                if(await accounts.HasHumanAdminAsync(token))throw new DemoException("Már létezik emberi admin. Használd a meglévő GM-accountot.",409);
                var name=WotlkCredentials.AccountName(q.Account);WotlkCredentials.ValidatePassword(q.Password,true);if(q.Password!=q.ConfirmPassword)throw new DemoException("A két jelszó nem egyezik.");
                var email=AccountSecurityService.Email(q.Email);var secret=RandomNumberGenerator.GetBytes(20);var salt=RandomNumberGenerator.GetBytes(32);var id=SecurityProtector.RandomToken();var expiry=Now.AddMinutes(10);
                try{await store.UpdateAsync(d=>{d.Challenges[id]=new(){Id=id,Kind="bootstrap",ActorKey=SecurityProtector.Hash(owner),Payload=JsonSerializer.Serialize(new Bootstrap(name,Convert.ToBase64String(salt),Convert.ToBase64String(WotlkCredentials.Verifier(name,q.Password,salt)),email,Convert.ToBase64String(secret))),ExpiresAt=expiry};return true;},token);return new("Párosítsd az első admin TOTP-védelmét.",await GetAsync(owner,token),NativeTotp.Enrollment(id,name,native().PortalTitle,secret,expiry));}finally{CryptographicOperations.ZeroMemory(secret);}
            case "admin-confirm":
                if(!await accounts.IsFactorConfigurationValidAsync(token))throw new DemoException("A TOTP master key nem egyezik az auth adatbázissal. Az üzemeltető ellenőrizze a beállítást.",409);
                var state=await store.ReadAsync(token);if(!state.Challenges.TryGetValue(q.ChallengeId,out var p)||p.Kind is not ("bootstrap" or "bootstrap-applying")||p.ActorKey!=SecurityProtector.Hash(owner)||p.ExpiresAt<=Now)throw new DemoException("A telepítési párosítás lejárt.",409);
                var b=JsonSerializer.Deserialize<Bootstrap>(p.Payload)!;var key=Convert.FromBase64String(b.Secret);long? step;byte[] factor;
                try{step=NativeTotp.Match(key,q.Code,Now);factor=b.Factor.Length>0?Convert.FromBase64String(b.Factor):NativeTotp.Encode(key,accounts.MasterKey);}finally{CryptographicOperations.ZeroMemory(key);}
                var codes=Enumerable.Range(0,10).Select(_=>Convert.ToHexString(RandomNumberGenerator.GetBytes(10))).ToArray();
                var intent=JsonSerializer.Serialize(b with{Factor=Convert.ToBase64String(factor),Recovery=codes.Select(SecurityProtector.Hash).ToArray(),Step=step??-1});
                var accepted=await store.UpdateAsync(d=>{if(!d.Challenges.TryGetValue(q.ChallengeId,out var pending)||pending.Kind is not ("bootstrap" or "bootstrap-applying")||pending.ActorKey!=SecurityProtector.Hash(owner)||pending.ExpiresAt<=Now||++pending.Attempts>8||step is null)return false;pending.Kind="bootstrap-applying";pending.Payload=intent;return true;},token);if(!accepted)throw new DemoException("Érvénytelen ellenőrzőkód.",401);
                var admin=await accounts.FindAsync(b.Name,token);
                if(admin is null)try{admin=await accounts.CreateAsync(b.Name,Convert.FromBase64String(b.Salt),Convert.FromBase64String(b.Verifier),b.Email,factor,true,q.BootstrapConnection,token);}catch(DemoException e)when(e.StatusCode==409){admin=await accounts.FindAsync(b.Name,token);}
                if(admin is not{GlobalAdmin:true}||admin.Technical||Convert.ToBase64String(admin.Salt)!=b.Salt||Convert.ToBase64String(admin.Verifier)!=b.Verifier||admin.Totp is null||!CryptographicOperations.FixedTimeEquals(admin.Totp,factor))throw new DemoException("Az account időközben változott. Indíts új párosítást.",409);
                await store.UpdateAsync(d=>{if(!d.Challenges.TryGetValue(q.ChallengeId,out var currentIntent)||currentIntent.Payload!=intent)throw new DemoException("A beállítás időközben változott. Próbáld újra.",409);d.Factors[admin.Key]=new(){Fingerprint=admin.FactorFingerprint,LastStep=step!.Value,RecoveryHashes=codes.Select(SecurityProtector.Hash).ToList()};d.SetupAdminId=admin.Id.ToString();d.SetupAdminFingerprint=admin.CredentialFingerprint;d.Challenges.Remove(q.ChallengeId);d.Audit.Add(new(admin.Key,"bootstrap-admin","completed",Now));return true;},token);return new("Az első WotLK admin elkészült. Mentsd el a recovery kódokat.",await GetAsync(owner,token),RecoveryCodes:codes);
            case "admin-existing":
                var a=await accounts.FindAsync(q.Account,token);if(a is not{GlobalAdmin:true,Totp:not null}||!a.PasswordMatches(q.Password))throw new DemoException("TOTP-védett, globális GM-account szükséges.",401);
                if(await security.CheckLoginAsync(a.Id.ToString(),q.Code,"",token))throw new DemoException("Előbb fejezd be a TOTP párosítását.",409);
                await store.UpdateAsync(d=>{d.SetupAdminId=a.Id.ToString();d.SetupAdminFingerprint=a.CredentialFingerprint;return true;},token);break;
            case "basics":
                var current=await store.ReadAsync(token);var profile=AccountSecurityService.ValidateMail(current.Mail with{PublicBaseUrl=q.PublicBaseUrl});
                if(q.PortalTitle.Length>100||q.Theme is not ("dalaran" or "icecrown" or "chronicle"))throw new DemoException("Érvénytelen arculati beállítás.");
                try{TimeZoneInfo.FindSystemTimeZoneById(q.TimeZone);}catch(TimeZoneNotFoundException){throw new DemoException("Válassz érvényes időzónát.");}
                await store.UpdateAsync(d=>{d.Mail=profile with{Revision=d.Mail.Revision+1};return true;},token);
                if(mode=="Native")
                {
                    var documents=new MySqlPortalDocumentStore(native(),data());
                    await documents.UpdateAsync(d=>d.Settings=d.Settings with{PortalTitle=q.PortalTitle,Theme=q.Theme,Policies=(d.Settings.Policies??new()) with{RewardTimeZone=q.TimeZone},Revision=d.Settings.Revision+1},token);
                }
                installation.Update(v=>{v.PublicBaseUrl=q.PublicBaseUrl;if(v.Native is null)v.Native=JsonSerializer.Deserialize<NativeOptions>(JsonSerializer.Serialize(native()))!;if(q.PortalTitle.Length>0)v.Native.PortalTitle=q.PortalTitle;});configurationChanged();break;
            case "complete":
                var status=await GetAsync(owner,token);if(status.Checks.Any(x=>x.Required&&x.State!="ready"))throw new DemoException("Előbb fejezd be a szükséges beállításokat.",409);
                await store.UpdateAsync(d=>{d.SetupComplete=true;d.Audit.Add(new("operator","setup-complete","completed",Now));return true;},token);installation.Complete();return new("A portál beállítása elkészült. Jelentkezz be az admin felületre.",new(false,true,mode,[],NextStep:"complete"));
            default: throw new DemoException("Ismeretlen telepítési lépés.");
        }
        return new("A beállítás mentve és ellenőrizve.",await GetAsync(owner,token));
    }
}
