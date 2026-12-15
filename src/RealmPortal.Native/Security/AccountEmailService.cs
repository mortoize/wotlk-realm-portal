using System.Security.Cryptography;
using System.Text.Json;
using RealmPortal.Contracts;

namespace RealmPortal.Native.Security;

public sealed partial class AccountSecurityService
{
    private sealed record EmailChange(string Email,string OriginalEmail,string Language="hu");
    private sealed record PendingRegistration(string Name,string Salt,string Verifier,string Email,string Language="hu");
    private sealed record PasswordChange(string Salt,string Verifier);
    private static void RealSender(SecurityDocument d){if(d.Mail.Provider is "disabled" or "dummy")throw new DemoException("Ehhez valódi levélküldőt kell beállítani.",409);}
    private static string Language(string value)=>value is "hu" or "en" or "de" or "es" or "ru"?value:"en";
    private string Queue(SecurityDocument d,string kind,string recipient,string link="",string language="hu",DateTimeOffset? expires=null)
    {
        if(d.Mail.Provider=="disabled")return "";
        var template=(d.Mail.Templates??[]).FirstOrDefault(x=>x.Kind==kind&&x.Language==Language(language))??MailTemplates.Defaults.First(x=>x.Kind==kind&&x.Language==Language(language));
        var subject=template.Subject.Replace("{server}",issuer);var text=template.Text.Replace("{server}",issuer).Replace("{link}",link);
        var messageId=Guid.NewGuid().ToString("N");d.Outbox.Add(new(){Id=messageId,Kind=kind,Recipient=recipient,Subject=subject,Text=text,Profile=d.Mail with{Templates=null,Policy=null},Secret=d.MailSecret,RefreshToken=d.RefreshToken,CreatedAt=Now,AvailableAt=Now,ExpiresAt=expires??Now.AddHours(24)});
        d.Outbox.RemoveAll(x=>x.CreatedAt<Now.AddDays(-30)&&x.Status is not ("processing" or "queued" or "retry"));
        if(d.Outbox.Count>2000)throw new DemoException("A levélküldési várólista megtelt. Próbáld újra később.",503);
        return messageId;
    }
    private void QueueAlert(SecurityDocument d,GameSecurityAccount a,string kind)
    {if(d.Factors.TryGetValue(a.Key,out var f)&&f.VerifiedEmail.Length>0&&string.Equals(f.VerifiedEmail,a.Email,StringComparison.OrdinalIgnoreCase)){if(d.Outbox.Count>=2000){Audit(d,a.Key,"security-mail:"+kind,"queue-full",Now);return;}Queue(d,kind,a.Email,language:f.Language);}}
    private string Link(SecurityDocument d,string token)=>d.Mail.PublicBaseUrl.TrimEnd('/')+"/account/email#token="+Uri.EscapeDataString(token);
    private async Task RequestVerification(GameSecurityAccount a,string email,string language,CancellationToken token)
    {
        email=Email(email,true);var access=SecurityProtector.RandomToken();await store.UpdateAsync(d=>{RealSender(d);if(!Attempt(d,"email:"+a.Key,5))throw new DemoException("Túl sok levélkérés. Próbáld később.",429);foreach(var old in d.Challenges.Where(x=>x.Value.ActorKey==a.Key&&x.Value.Kind=="email").Select(x=>x.Key).ToArray())d.Challenges.Remove(old);var id=SecurityProtector.Hash(access);d.Challenges[id]=new(){Id=id,Kind="email",ActorKey=a.Key,Fingerprint=a.CredentialFingerprint,Payload=JsonSerializer.Serialize(new EmailChange(email,a.Email,Language(language))),ExpiresAt=Now.AddHours(24)};Queue(d,"verify-email",email,Link(d,access),language,expires:Now.AddHours(24));return true;},token);
    }
    public async Task<RegistrationResult> RegisterAsync(RegistrationRequest q,CancellationToken token=default)
    {
        var name=WotlkCredentials.AccountName(q.Account);WotlkCredentials.ValidatePassword(q.Password,true);if(q.Password!=q.ConfirmPassword)throw new DemoException("A két jelszó nem egyezik.");
        var d=await store.ReadAsync(token);var email=Email(q.Email,Policy(d).EmailRequired);var salt=RandomNumberGenerator.GetBytes(32);var verifier=WotlkCredentials.Verifier(name,q.Password,salt);
        if(Policy(d).EmailRequired)
        {
            RealSender(d);var access=SecurityProtector.RandomToken();await store.UpdateAsync(state=>{if(!Attempt(state,"register:"+name,5))throw new DemoException("Túl sok regisztrációs kérés.",429);var id=SecurityProtector.Hash(access);state.Challenges[id]=new(){Id=id,Kind="registration",ActorKey=name,Payload=JsonSerializer.Serialize(new PendingRegistration(name,Convert.ToBase64String(salt),Convert.ToBase64String(verifier),email,Language(q.Language))),ExpiresAt=Now.AddHours(24)};Queue(state,"verify-email",email,Link(state,access),q.Language,expires:Now.AddHours(24));return true;},token);
            return new(name,"A regisztráció megerősítésre vár. Ellenőrizd az e-mail-címedet.",true);
        }
        var a=await accounts.CreateAsync(name,salt,verifier,email,null,false,token:token);if(email.Length>0&&d.Mail.Provider is not ("disabled" or "dummy"))await RequestVerification(a,email,q.Language,token);
        return new(name,"A WotLK account elkészült. Jelentkezz be a játékban vagy a portálon.");
    }
    public async Task<SecurityResult> PublicEmailAsync(PublicEmailRequest q,CancellationToken token=default)
    {
        const string generic="Ha az accounthoz tartozik ellenőrzött e-mail-cím, elküldjük a helyreállítás lépéseit.";
        if(q.Action=="forgot-password")
        {
            GameSecurityAccount? a;try{a=await accounts.FindAsync(q.Account,token);}catch(DemoException){return new(generic);}
            if(a is null||a.Blocked||a.Technical)return new(generic);var access=SecurityProtector.RandomToken();
            await store.UpdateAsync(d=>{if(!Attempt(d,"forgot:"+a.Key,5))return false;var f=Factor(d,a);if(f.VerifiedEmail.Length==0||!string.Equals(f.VerifiedEmail,a.Email,StringComparison.OrdinalIgnoreCase)||d.Mail.Provider is "disabled" or "dummy")return false;var id=SecurityProtector.Hash(access);d.Challenges[id]=new(){Id=id,Kind="password",ActorKey=a.Key,Fingerprint=a.CredentialFingerprint,ExpiresAt=Now.AddMinutes(30)};Queue(d,"reset-password",a.Email,Link(d,access),q.Language,Now.AddMinutes(30));return true;},token);return new(generic);
        }
        if(q.Token.Length!=64)throw new DemoException("Az ellenőrző hivatkozás érvénytelen vagy lejárt.",409);
        var idHash=SecurityProtector.Hash(q.Token);var snapshot=await store.ReadAsync(token);if(!snapshot.Challenges.TryGetValue(idHash,out var p)||p.ExpiresAt<=Now)throw new DemoException("Az ellenőrző hivatkozás érvénytelen vagy lejárt.",409);
        if(q.Action=="inspect")return new(p.Kind is "password" or "password-applying"?"password":"verify");
        if(p.Kind is "registration" or "registration-applying"&&q.Action=="confirm")
        {
            var pending=JsonSerializer.Deserialize<PendingRegistration>(p.Payload)!;
            var claimed=await Claim(idHash,"registration",token,p.Kind=="registration-applying");if(!claimed)throw new DemoException("A hivatkozás már felhasznált vagy lejárt.",409);
            var a=await accounts.FindAsync(pending.Name,token);
            if(a is null)try{a=await accounts.CreateAsync(pending.Name,Convert.FromBase64String(pending.Salt),Convert.FromBase64String(pending.Verifier),pending.Email,null,false,token:token);}catch(DemoException e)when(e.StatusCode==409){a=await accounts.FindAsync(pending.Name,token);}
            if(a is null||!SecurityProtector.Equal(Convert.ToBase64String(a.Salt),pending.Salt)||!SecurityProtector.Equal(Convert.ToBase64String(a.Verifier),pending.Verifier)||!string.Equals(a.Email,pending.Email,StringComparison.OrdinalIgnoreCase))throw new DemoException("Ez az accountnév már foglalt vagy az account változott.",409);
            await store.UpdateAsync(d=>{if(!d.Challenges.Remove(idHash))return false;Factor(d,a).VerifiedEmail=a.Email;Factor(d,a).Language=pending.Language;Audit(d,a.Key,"registration-verified","completed",Now);return true;},token);return new("Az e-mail-cím igazolva, a WotLK account elkészült.");
        }
        var separator=p.ActorKey.LastIndexOf(':');var account=separator<0?null:await accounts.FindIdAsync(p.ActorKey[(separator+1)..],token);
        if(account is null||account.Key!=p.ActorKey||account.Blocked||account.Technical||p.Kind!="password-applying"&&account.CredentialFingerprint!=p.Fingerprint)throw new DemoException("Az account változott. Kérj új hivatkozást.",409);
        if(p.Kind is "email" or "email-applying"&&q.Action=="confirm")
        {
            var next=JsonSerializer.Deserialize<EmailChange>(p.Payload)!;if(!string.Equals(next.OriginalEmail,account.Email,StringComparison.OrdinalIgnoreCase)&&!(p.Kind=="email-applying"&&string.Equals(next.Email,account.Email,StringComparison.OrdinalIgnoreCase)))throw new DemoException("Az e-mail-cím időközben változott.",409);
            if(!await Claim(idHash,"email",token,p.Kind=="email-applying"))throw new DemoException("A hivatkozás már felhasznált.",409);
            if(!string.Equals(next.Email,account.Email,StringComparison.OrdinalIgnoreCase)&&!await accounts.ChangeEmailAsync(account,next.Email,token))throw new DemoException("Az account időközben változott.",409);
            var fresh=await accounts.FindIdAsync(account.Id.ToString(),token);if(fresh is null||!string.Equals(fresh.Email,next.Email,StringComparison.OrdinalIgnoreCase))throw new DemoException("A cím módosítása még nem igazolható.",503);
            await store.UpdateAsync(d=>{if(!d.Challenges.Remove(idHash))return false;QueueAlert(d,account with{Email=next.OriginalEmail},"email-changed");Factor(d,fresh).VerifiedEmail=fresh.Email;Factor(d,fresh).Language=next.Language;QueueAlert(d,fresh,"email-changed");Audit(d,fresh.Key,"email-verified","completed",Now);return true;},token);return new("Az e-mail-cím ellenőrizve.");
        }
        if(p.Kind is "password" or "password-applying"&&q.Action=="reset-password")
        {
            WotlkCredentials.ValidatePassword(q.Password,true);if(q.Password!=q.ConfirmPassword)throw new DemoException("A két jelszó nem egyezik.");
            // A reset link never removes or replaces the common native second factor.
            PasswordChange change;
            if(p.Kind=="password-applying")
            {
                if(!await store.UpdateAsync(d=>Attempt(d,"reset-resume:"+account.Key),token))throw new DemoException("Túl sok helyreállítási próbálkozás. Próbáld később.",429);
                change=JsonSerializer.Deserialize<PasswordChange>(p.Payload)!;
                if(!WotlkCredentials.Verify(account.Name,q.Password,Convert.FromBase64String(change.Salt),Convert.FromBase64String(change.Verifier)))throw new DemoException("A helyreállítás másik jelszóval már folyamatban van.",409);
                var already=Convert.ToBase64String(account.Salt)==change.Salt&&Convert.ToBase64String(account.Verifier)==change.Verifier;
                if(!already&&account.CredentialFingerprint!=p.Fingerprint)throw new DemoException("Az account időközben változott.",409);
                if(!await Claim(idHash,"password",token,true))throw new DemoException("A hivatkozás már felhasznált.",409);
            }
            else
            {
                var salt=RandomNumberGenerator.GetBytes(32);change=new(Convert.ToBase64String(salt),Convert.ToBase64String(WotlkCredentials.Verifier(account.Name,q.Password,salt)));var step=Match(account,q.Code);
                var valid=await store.UpdateAsync(d=>{if(!d.Challenges.TryGetValue(idHash,out var current)||current.Kind!="password"||current.ExpiresAt<=Now||!Attempt(d,"reset:"+account.Key))return false;if(account.Totp is not null){var f=Factor(d,account);if(step is not {} n||n<=f.LastStep)return false;f.LastStep=n;}current.Kind="password-applying";current.Payload=JsonSerializer.Serialize(change);return true;},token);if(!valid)throw Rejected();
            }
            if(Convert.ToBase64String(account.Salt)!=change.Salt||Convert.ToBase64String(account.Verifier)!=change.Verifier)
                await accounts.ChangePasswordAsync(account,Convert.FromBase64String(change.Salt),Convert.FromBase64String(change.Verifier),token);
            var readback=await accounts.FindIdAsync(account.Id.ToString(),token);if(readback is null||Convert.ToBase64String(readback.Salt)!=change.Salt||Convert.ToBase64String(readback.Verifier)!=change.Verifier)throw new DemoException("A jelszó mentése még nem igazolható. Próbáld újra ugyanazzal a jelszóval.",503);
            await store.UpdateAsync(d=>{if(!d.Challenges.Remove(idHash))return false;QueueAlert(d,account,"password-changed");Audit(d,account.Key,"password-reset","completed",Now);return true;},token);return new("A közös játék- és portáljelszó megváltozott. Jelentkezz be újra.");
        }
        throw new DemoException("Érvénytelen e-mail-művelet.");
    }
    private Task<bool> Claim(string id,string kind,CancellationToken token,bool resume=false)=>store.UpdateAsync(d=>{if(!d.Challenges.TryGetValue(id,out var p)||p.ExpiresAt<=Now)return false;if(p.Kind==kind){p.Kind=kind+"-applying";return true;}return resume&&p.Kind==kind+"-applying";},token);
}
