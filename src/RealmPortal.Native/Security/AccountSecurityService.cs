using System.Security.Cryptography;
using System.Text.Json;
using System.Net.Mail;
using RealmPortal.Contracts;

namespace RealmPortal.Native.Security;

public interface IAccountSecurityGate
{
    Task<bool> CheckLoginAsync(string accountId,string code,string recoveryCode,CancellationToken token=default);
    Task<RegistrationResult> RegisterAsync(RegistrationRequest request,CancellationToken token=default);
    Task<bool> IsRequiredAsync(string accountId,CancellationToken token=default);
    Task<SecurityPolicy> GetPolicyAsync(CancellationToken token=default);
}

public sealed partial class AccountSecurityService(ISecurityStore store,IGameSecurityStore accounts,TimeProvider time,string issuer,IMailTransport transport) : IAccountSecurityGate
{
    private DateTimeOffset Now=>time.GetUtcNow();
    private static DemoException Rejected()=>new("Érvénytelen account, jelszó vagy ellenőrzőkód.",401);
    private static SecurityPolicy Policy(SecurityDocument d)=>d.Mail.Policy??new();
    private static bool Required(GameSecurityAccount a,SecurityDocument d)=>a.GmLevel>0?Policy(d).AdminTotpRequired:Policy(d).PlayerTotpRequired;
    private static FactorState Factor(SecurityDocument d,GameSecurityAccount a)
    {
        if(!d.Factors.TryGetValue(a.Key,out var f))d.Factors[a.Key]=f=new();
        if(f.Fingerprint!=a.FactorFingerprint){f.Fingerprint=a.FactorFingerprint;f.LastStep=-1;f.RecoveryHashes.Clear();}
        return f;
    }
    private static void Audit(SecurityDocument d,string actor,string action,string result,DateTimeOffset now){d.Audit.Add(new(actor,action,result,now));if(d.Audit.Count>500)d.Audit.RemoveRange(0,d.Audit.Count-500);}
    private bool Attempt(SecurityDocument d,string key,int maximum=8)
    {
        foreach(var expired in d.Challenges.Where(x=>x.Value.ExpiresAt<=Now).Select(x=>x.Key).ToArray())d.Challenges.Remove(expired);
        foreach(var expired in d.Throttles.Where(x=>x.Value.Until<=Now).Select(x=>x.Key).ToArray())d.Throttles.Remove(expired);
        if(!d.Throttles.TryGetValue(key,out var throttle))d.Throttles[key]=throttle=new(){Until=Now.AddMinutes(15)};
        return ++throttle.Count<=maximum;
    }
    private async Task<GameSecurityAccount> Account(PortalActor actor,CancellationToken token)
    {var a=await accounts.FindIdAsync(actor.AccountId,token);if(a is null||a.Domain!=actor.AuthDomainId||a.Blocked||a.Technical)throw Rejected();return a;}
    private long? Match(GameSecurityAccount a,string code)
    {if(a.Totp is null)return null;var secret=WotlkCredentials.TotpSecret(a.Totp,accounts.MasterKey);try{return NativeTotp.Match(secret,code,Now);}finally{CryptographicOperations.ZeroMemory(secret);}}
    private async Task<bool> Proof(GameSecurityAccount a,string password,string code,string recovery,bool enrollmentOnly,CancellationToken token)
    {
        var passwordValid=a.PasswordMatches(password);long? step=null;try{if(passwordValid&&!enrollmentOnly)step=Match(a,code);}catch(CryptographicException){}
        return await store.UpdateAsync(d=>
        {
            if(!Attempt(d,"proof:"+a.Key))return false;
            if(!passwordValid)return false;
            if(a.Totp is null||enrollmentOnly)return true;
            var f=Factor(d,a);
            if(step is {} n&&n>f.LastStep){f.LastStep=n;return true;}
            return recovery.Length>0&&f.RecoveryHashes.Remove(SecurityProtector.Hash(recovery.Trim().ToUpperInvariant()));
        },token);
    }
    public async Task<bool> CheckLoginAsync(string accountId,string code,string recoveryCode,CancellationToken token=default)
    {
        var a=await accounts.FindIdAsync(accountId,token)??throw Rejected();if(a.Technical||a.Blocked)throw Rejected();if(a.Totp is not null&&!await accounts.IsFactorConfigurationValidAsync(token))throw new DemoException("A TOTP master key nem egyezik az auth adatbázissal. Az üzemeltető ellenőrizze a beállítást.",503);await ReconcileAsync(a,token);
        long? step=null;try{step=Match(a,code);}catch(CryptographicException){throw Rejected();}
        var result=await store.UpdateAsync(d=>
        {
            if(!Attempt(d,"login:"+a.Key,20))return -1;
            var f=Factor(d,a);
            if(a.Totp is null)return Required(a,d)?1:0;
            if(recoveryCode.Length>0){if(!f.RecoveryHashes.Remove(SecurityProtector.Hash(recoveryCode.Trim().ToUpperInvariant())))return -1;Audit(d,a.Key,"totp-recovery","accepted",Now);return 1;}
            if(step is not {} n||n<=f.LastStep)return -1;f.LastStep=n;return 0;
        },token);
        if(result<0)throw Rejected();return result==1;
    }
    public async Task<bool> IsRequiredAsync(string id,CancellationToken token=default){var a=await accounts.FindIdAsync(id,token)??throw Rejected();return Required(a,await store.ReadAsync(token));}
    public async Task<SecurityPolicy> GetPolicyAsync(CancellationToken token=default)=>Policy(await store.ReadAsync(token));
    /// <summary>Fresh proof for an account-owned sensitive action; never issues another login identity.</summary>
    public async Task<string> VerifySensitiveActionAsync(PortalActor actor,string password,string code,CancellationToken token=default)
    {
        if(actor.SecurityOnly)throw new DemoException("Előbb fejezd be a TOTP párosítását.",403);
        var a=await Account(actor,token);
        if(a.Totp is null&&Required(a,await store.ReadAsync(token)))throw new DemoException("Előbb állítsd be a TOTP-védelmet.",403);
        if(a.Totp is not null&&!await accounts.IsFactorConfigurationValidAsync(token))throw new DemoException("A TOTP beállítását az üzemeltetőnek ellenőriznie kell.",503);
        if(!await Proof(a,password,code,"",false,token))throw Rejected();
        return a.CredentialFingerprint;
    }
    public async Task<AccountSecurity> GetAsync(PortalActor actor,CancellationToken token=default)
    {
        var a=await Account(actor,token);var d=await store.ReadAsync(token);var f=d.Factors.GetValueOrDefault(a.Key);var matching=f?.Fingerprint==a.FactorFingerprint;
        var pending=d.Challenges.Values.Where(x=>x.ActorKey==a.Key&&x.Fingerprint==a.CredentialFingerprint&&x.ExpiresAt>Now&&x.Kind is "email" or "email-applying").OrderByDescending(x=>x.ExpiresAt).FirstOrDefault();
        var pendingAddress=pending is null?"":JsonSerializer.Deserialize<EmailChange>(pending.Payload)?.Email??"";
        return new(a.Totp is not null,Required(a,d),actor.SecurityOnly,matching?f!.RecoveryHashes.Count:0,a.Email,f?.VerifiedEmail.Length>0&&string.Equals(f.VerifiedEmail,a.Email,StringComparison.OrdinalIgnoreCase),Policy(d),actor.IsAdmin&&a.GlobalAdmin&&a.Totp is not null&&!actor.SecurityOnly,pendingAddress,pending?.ExpiresAt,d.Mail.Provider is not ("disabled" or "dummy"));
    }
    public async Task<SecurityResult> ExecuteAsync(PortalActor actor,SecurityCommand q,CancellationToken token=default)
    {
        var a=await Account(actor,token);
        if(q.Action is SecurityAction.BeginTotp or SecurityAction.ConfirmTotp&&!await accounts.IsFactorConfigurationValidAsync(token))throw new DemoException("A TOTP master key nem egyezik az auth adatbázissal. Az üzemeltető ellenőrizze a beállítást.",409);
        if(actor.SecurityOnly&&q.Action is not (SecurityAction.BeginTotp or SecurityAction.ConfirmTotp))throw new DemoException("Előbb állítsd be a TOTP-védelmet.",403);
        if(q.Action==SecurityAction.ConfirmTotp)return await Confirm(a,q,token);
        if(!await Proof(a,q.Password,q.Code,q.RecoveryCode,actor.SecurityOnly,token))throw Rejected();
        switch(q.Action)
        {
            case SecurityAction.BeginTotp:
                var secret=RandomNumberGenerator.GetBytes(20);var id=SecurityProtector.RandomToken();var expiry=Now.AddMinutes(10);
                try{await store.UpdateAsync(d=>{foreach(var old in d.Challenges.Where(x=>x.Value.ActorKey==a.Key&&x.Value.Kind=="totp").Select(x=>x.Key).ToArray())d.Challenges.Remove(old);d.Challenges[id]=new(){Id=id,Kind="totp",ActorKey=a.Key,Fingerprint=a.CredentialFingerprint,Payload=Convert.ToBase64String(secret),ExpiresAt=expiry};return true;},token);return new("Olvasd be a QR-kódot, majd add meg az alkalmazás kódját.",Enrollment:NativeTotp.Enrollment(id,a.Name,issuer,secret,expiry));}finally{CryptographicOperations.ZeroMemory(secret);}
            case SecurityAction.DisableTotp:
                if(Required(a,await store.ReadAsync(token)))throw new DemoException("A TOTP ezen az accounton kötelező. Kikapcsolás helyett párosíts új alkalmazást.",409);
                if(a.Totp is null)return new("A TOTP nincs bekapcsolva.",await GetAsync(actor,token));
                await store.UpdateAsync(d=>{Audit(d,a.Key,"totp-disable","requested",Now);return true;},token);
                if(!await accounts.ReplaceFactorAsync(a,null,token))throw new DemoException("Az account időközben változott. Jelentkezz be újra.",409);
                await store.UpdateAsync(d=>{var f=Factor(d,a with{Totp=null});f.RecoveryHashes.Clear();Audit(d,a.Key,"totp-disable","completed",Now);QueueAlert(d,a,"totp-changed");return true;},token);return new("A TOTP kikapcsolva. Jelentkezz be újra.");
            case SecurityAction.RegenerateRecovery:
                if(a.Totp is null)throw new DemoException("Előbb kapcsold be a TOTP-védelmet.",409);
                var codes=RecoveryCodes();await store.UpdateAsync(d=>{Factor(d,a).RecoveryHashes=codes.Select(SecurityProtector.Hash).ToList();Audit(d,a.Key,"recovery-regenerate","completed",Now);return true;},token);return new("Mentsd el az új recovery kódokat. A korábbiak érvénytelenek.",await GetAsync(actor,token),RecoveryCodes:codes);
            case SecurityAction.VerifyEmail: await RequestVerification(a,a.Email,q.Language,token);return new("Az ellenőrző levél küldésre vár.",await GetAsync(actor,token));
            case SecurityAction.ChangeEmail: await RequestVerification(a,Email(q.Email,true),q.Language,token);return new("Az új címre elküldtük az ellenőrzést. A cím csak megerősítés után változik.",await GetAsync(actor,token));
            case SecurityAction.ResetAccountTotp:
                if(!actor.IsAdmin||!a.GlobalAdmin||a.Totp is null)throw new DemoException("Globális, TOTP-védett GM-jog szükséges.",403);
                var target=await accounts.FindAsync(q.TargetAccount,token)??throw new DemoException("Az account nem található.",404);
                if(target.Technical||target.Id==a.Id)throw new DemoException("Ehhez az accounthoz a saját helyreállítási folyamat szükséges.",409);
                await store.UpdateAsync(d=>{Audit(d,a.Key,"totp-reset:"+target.Key,"requested",Now);return true;},token);
                if(!await accounts.ReplaceFactorAsync(target,null,token))throw new DemoException("Az account időközben változott.",409);
                await store.UpdateAsync(d=>{Factor(d,target with{Totp=null});Audit(d,a.Key,"totp-reset:"+target.Key,"completed",Now);QueueAlert(d,target,"totp-changed");return true;},token);return new("A TOTP visszaállítva. Kötelező védelem esetén a következő portálbelépés új párosítást kér.");
            default: throw new DemoException("Ismeretlen biztonsági művelet.");
        }
    }
    private async Task<SecurityResult> Confirm(GameSecurityAccount a,SecurityCommand q,CancellationToken token)
    {
        var d=await store.ReadAsync(token);if(!d.Challenges.TryGetValue(q.ChallengeId,out var pending)||pending.Kind!="totp"||pending.ActorKey!=a.Key||pending.Fingerprint!=a.CredentialFingerprint||pending.ExpiresAt<=Now)throw new DemoException("A párosítás lejárt vagy az account változott. Indítsd újra.",409);
        var secret=Convert.FromBase64String(pending.Payload);var codes=RecoveryCodes();byte[] replacement;
        try
        {
            var step=NativeTotp.Match(secret,q.Code,Now);
            var valid=await store.UpdateAsync(state=>{if(!state.Challenges.TryGetValue(q.ChallengeId,out var p)||p.Kind!="totp"||p.ActorKey!=a.Key||p.ExpiresAt<=Now||++p.Attempts>8)return false;if(step is null)return false;p.Kind="factor-apply";p.Payload=JsonSerializer.Serialize(new FactorChange(Convert.ToBase64String(NativeTotp.Encode(secret,accounts.MasterKey)),codes.Select(SecurityProtector.Hash).ToArray(),step.Value));return true;},token);
            if(!valid)throw Rejected();replacement=NativeTotp.Encode(secret,accounts.MasterKey);
            // Persist precisely the same ciphertext as the intent, including its random IV.
            var intent=JsonSerializer.Deserialize<FactorChange>((await store.ReadAsync(token)).Challenges[q.ChallengeId].Payload)!;replacement=Convert.FromBase64String(intent.Replacement);
            if(!await accounts.ReplaceFactorAsync(a,replacement,token))throw new DemoException("Az account időközben változott. Indíts új párosítást.",409);
            var readback=await accounts.FindIdAsync(a.Id.ToString(),token);if(readback is null||readback.FactorFingerprint!=(a with{Totp=replacement}).FactorFingerprint)throw new DemoException("A TOTP mentése még nem igazolható. Jelentkezz be újra.",503);
            await FinalizeFactor(readback,q.ChallengeId,intent,token);
            return new("A közös játék- és portál-TOTP aktív. Mentsd el a recovery kódokat, majd a következő friss kóddal jelentkezz be újra.",RecoveryCodes:codes);
        }
        finally{CryptographicOperations.ZeroMemory(secret);}
    }
    private sealed record FactorChange(string Replacement,string[] Recovery,long Step);
    private Task<bool> FinalizeFactor(GameSecurityAccount a,string id,FactorChange change,CancellationToken token)=>store.UpdateAsync(d=>{if(!d.Challenges.TryGetValue(id,out var pending)||pending.Kind!="factor-apply"||pending.ActorKey!=a.Key)return false;var f=Factor(d,a);f.LastStep=change.Step;f.RecoveryHashes=change.Recovery.ToList();d.Challenges.Remove(id);Audit(d,a.Key,"totp-enroll","completed",Now);QueueAlert(d,a,"totp-changed");return true;},token);
    public async Task ReconcileAsync(GameSecurityAccount a,CancellationToken token=default)
    {var d=await store.ReadAsync(token);foreach(var p in d.Challenges.Values.Where(x=>x.ActorKey==a.Key&&x.Kind=="factor-apply")){var change=JsonSerializer.Deserialize<FactorChange>(p.Payload)!;if((a with{Totp=Convert.FromBase64String(change.Replacement)}).FactorFingerprint==a.FactorFingerprint)await FinalizeFactor(a,p.Id,change,token);}}
    private static string[] RecoveryCodes()=>Enumerable.Range(0,10).Select(_=>Convert.ToHexString(RandomNumberGenerator.GetBytes(10))).ToArray();
    public async Task OperatorRecoveryAsync(string account,CancellationToken token=default)
    {
        var a=await accounts.FindAsync(account,token);if(a is not{GlobalAdmin:true}||a.Technical)throw new DemoException("Globális GM-jog szükséges.",403);
        await store.UpdateAsync(d=>{Audit(d,"local-operator","totp-break-glass:"+a.Key,"requested",Now);return true;},token);
        if(!await accounts.ReplaceFactorAsync(a,null,token))throw new DemoException("Az account időközben változott.",409);
        var fresh=await accounts.FindIdAsync(a.Id.ToString(),token);if(fresh is null||fresh.Totp is not null)throw new DemoException("A TOTP mentése még nem igazolható. Jelentkezz be újra.",503);
        await store.UpdateAsync(d=>{Factor(d,fresh);Audit(d,"local-operator","totp-break-glass:"+a.Key,"completed",Now);QueueAlert(d,fresh,"totp-changed");return true;},token);
    }
    internal static string Email(string? value,bool required=false){var e=value?.Trim()??"";if(e.Length>255||required&&e.Length==0||e.Length>0&&(!MailAddress.TryCreate(e,out var parsed)||parsed.Address!=e))throw new DemoException("Érvénytelen e-mail-cím.");return e;}
}
