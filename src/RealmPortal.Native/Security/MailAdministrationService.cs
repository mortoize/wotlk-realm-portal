using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using RealmPortal.Contracts;

namespace RealmPortal.Native.Security;

public sealed partial class AccountSecurityService
{
    private async Task<GameSecurityAccount> Administrator(PortalActor actor,CancellationToken token)
    {var a=await Account(actor,token);if(!actor.IsAdmin||actor.SecurityOnly||!a.GlobalAdmin)throw new DemoException("Globális GM-jog szükséges.",403);if(a.Totp is null&&Policy(await store.ReadAsync(token)).AdminTotpRequired)throw new DemoException("Előbb állítsd be a TOTP-védelmet.",403);return a;}
    private static MailSettings PublicSettings(SecurityDocument d)=>d.Mail with{HasSecret=d.MailSecret.Length>0,Connected=d.RefreshToken.Length>0||d.Mail.Authentication is "client-credentials" or "microsoft-app"&&d.MailSecret.Length>0,Templates=MailTemplates.Defaults.Select(t=>(d.Mail.Templates??[]).FirstOrDefault(x=>x.Kind==t.Kind&&x.Language==t.Language)??t).ToArray()};
    private static string Mask(string address){var at=address.IndexOf('@');return at>0?address[..1]+"***"+address[at..]:"***";}
    public async Task<MailAdministration> GetMailAsync(PortalActor actor,CancellationToken token=default)
    {await Administrator(actor,token);return MailView(await store.ReadAsync(token));}
    private static MailAdministration MailView(SecurityDocument d)=>new(PublicSettings(d),d.Outbox.OrderByDescending(x=>x.CreatedAt).Take(100).Select(x=>new MailLogEntry(x.Id,x.Kind,Mask(x.Recipient),x.Status,x.Attempts,x.CreatedAt,x.Error,x.Status=="synthetic",x.Status=="synthetic"?x.Text:null)).ToArray());
    public static MailSettings ValidateMail(MailSettings p)
    {
        if(p.Provider is not ("disabled" or "dummy" or "smtp" or "microsoft365" or "gmail" or "ses" or "sendgrid" or "postmark" or "brevo" or "resend"))throw new DemoException("Ismeretlen levélküldő.");
        if(p.Provider is not ("disabled" or "dummy"))
        {
            Email(p.FromAddress,true);Email(p.ReplyTo);if(p.FromName.Length>100||p.FromName.Any(c=>c is '\r' or '\n'))throw new DemoException("Érvénytelen feladónév.");
            if(p.Provider is not ("microsoft365" or "gmail")&&(string.IsNullOrWhiteSpace(p.Host)||p.Host.Length>255||p.Host.Any(char.IsWhiteSpace)||p.Host.Contains('/')||p.Port is <1 or >65535||p.Transport is not ("starttls" or "tls")||string.IsNullOrWhiteSpace(p.Username)))throw new DemoException("Ellenőrizd az SMTP-címet, portot, titkosítást és felhasználónevet.");
            if(p.Provider is "microsoft365" or "gmail"||p.Authentication is "microsoft-oauth" or "microsoft-app" or "google-oauth")
            {if(string.IsNullOrWhiteSpace(p.ClientId)||p.ClientId.Length>256)throw new DemoException("Az OAuth alkalmazásazonosító hiányzik.");if((p.Provider=="microsoft365"||p.Authentication.StartsWith("microsoft-",StringComparison.Ordinal))&&!Regex.IsMatch(p.TenantId,@"\A[A-Za-z0-9._-]{1,100}\z"))throw new DemoException("Érvénytelen Microsoft tenantazonosító.");}
            if(p.Provider=="gmail"&&p.Authentication!="oauth2"||p.Provider=="microsoft365"&&p.Authentication is not ("oauth2" or "client-credentials"))throw new DemoException("Ehhez a providerhez OAuth-hitelesítés szükséges.");
        }
        if(p.Authentication is not ("password" or "oauth2" or "client-credentials" or "microsoft-oauth" or "microsoft-app" or "google-oauth"))throw new DemoException("Ismeretlen hitelesítési mód.");
        if(!Uri.TryCreate(p.PublicBaseUrl,UriKind.Absolute,out var url)||url.UserInfo.Length>0||url.Query.Length>0||url.Fragment.Length>0||url.AbsolutePath!="/"||url.Scheme!="https"&&!(url.Scheme=="http"&&url.IsLoopback))throw new DemoException("HTTPS portálcím szükséges; helyi próbához localhost HTTP is használható.");
        if((p.Policy??new()).EmailRequired&&p.Provider is "disabled" or "dummy")throw new DemoException("Kötelező e-mail-ellenőrzéshez valódi levélküldő szükséges.");
        var templates=p.Templates??MailTemplates.Defaults;if(templates.Length>30||templates.GroupBy(x=>(x.Kind,x.Language)).Any(x=>x.Count()>1))throw new DemoException("Ismétlődő vagy túl sok levélsablon.");
        foreach(var t in templates)
        {if(!MailTemplates.Defaults.Any(x=>x.Kind==t.Kind&&x.Language==t.Language)||t.Subject.Length is <1 or >200||t.Subject.Any(c=>c is '\r' or '\n')||t.Text.Length is <1 or >12000||Regex.Matches(t.Subject+t.Text,@"\{([^}]+)\}").Any(m=>m.Groups[1].Value is not ("server" or "link"))||t.Kind is "verify-email" or "reset-password"&&!t.Text.Contains("{link}",StringComparison.Ordinal))throw new DemoException("Érvénytelen levélsablon. Használható változók: {server}, {link}.");}
        return p with{FromAddress=p.FromAddress.Trim(),ReplyTo=p.ReplyTo.Trim(),PublicBaseUrl=p.PublicBaseUrl.TrimEnd('/'),Policy=p.Policy??new(),Templates=templates,HasSecret=false,Connected=false};
    }
    public async Task<MailAdministration> SaveMailAsync(PortalActor actor,MailSettingsUpdate q,CancellationToken token=default)
    {
        var a=await Administrator(actor,token);var next=ValidateMail(q.Settings);
        if(q.Secret.Length>8192||q.RefreshToken.Length>16384)throw new DemoException("Túl hosszú hitelesítési adat.");
        await store.UpdateAsync(d=>
        {
            if(d.Mail.Revision!=q.Settings.Revision)throw new DemoException("A beállítás időközben változott. Töltsd újra.",409);
            var changed=d.Mail.Provider!=next.Provider||d.Mail.ClientId!=next.ClientId||d.Mail.TenantId!=next.TenantId||d.Mail.Authentication!=next.Authentication;
            if(changed){d.MailSecret="";d.RefreshToken="";}if(q.ClearSecret){d.MailSecret="";d.RefreshToken="";}if(q.Secret.Length>0)d.MailSecret=q.Secret;if(q.RefreshToken.Length>0)d.RefreshToken=q.RefreshToken;
            d.Mail=next with{Revision=d.Mail.Revision+1};Audit(d,a.Key,"mail-settings","saved",Now);return true;
        },token);return MailView(await store.ReadAsync(token));
    }
    private sealed record OAuthPending(string Verifier,string Profile,string Session);
    private static string Profile(MailSettings p)=>SecurityProtector.Hash(JsonSerializer.Serialize(p with{Templates=null,HasSecret=false,Connected=false}));
    public async Task<MailActionResult> MailAsync(PortalActor actor,MailAction q,CancellationToken token=default)
    {
        var a=await Administrator(actor,token);var d=await store.ReadAsync(token);
        switch(q.Action)
        {
            case "probe": await transport.ProbeAsync(d.Mail,d.MailSecret,d.RefreshToken,token);return new(d.Mail.Provider=="dummy"?"A Dummy tesztpostafiók elérhető. Nem küld valódi levelet.":"A levélküldő kapcsolata és hitelesítése működik. Kézbesítést tesztlevéllel ellenőrizhetsz.");
            case "test":
                var recipient=Email(q.Recipient,true);var messageId=await store.UpdateAsync(state=>{if(!Attempt(state,"test-mail:"+a.Key,10))throw new DemoException("Túl sok tesztlevél.",429);if(state.Mail.Provider=="disabled")throw new DemoException("Válassz levélküldőt.",409);var id=Queue(state,"test",recipient,language:q.Language);Audit(state,a.Key,"test-mail","queued",Now);return id;},token);return new("A tesztlevél küldésre vár. Az eredmény a küldési naplóban látható.",MessageId:messageId);
            case "preview":
                var template=(d.Mail.Templates??MailTemplates.Defaults).FirstOrDefault(x=>x.Kind==q.Kind&&x.Language==Language(q.Language))??MailTemplates.Defaults.First(x=>x.Kind==q.Kind&&x.Language==Language(q.Language));return new("Levélelőnézet",Preview:template.Subject.Replace("{server}",issuer)+"\n\n"+template.Text.Replace("{server}",issuer).Replace("{link}",d.Mail.PublicBaseUrl+"/account/email?token=PREVIEW"));
            case "oauth-start":
                if(d.Mail.Provider is not ("microsoft365" or "gmail")&&d.Mail.Authentication is not ("microsoft-oauth" or "google-oauth"))throw new DemoException("Válassz OAuth levélküldőt.");
                if(d.MailSecret.Length==0)throw new DemoException("Előbb mentsd az OAuth alkalmazás titkát.",409);
                var stateToken=SecurityProtector.RandomToken();var verifier=SecurityProtector.RandomToken();var challenge=Convert.ToBase64String(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))).TrimEnd('=').Replace('+','-').Replace('/','_');var key=SecurityProtector.Hash(stateToken);
                await store.UpdateAsync(state=>{state.Challenges[key]=new(){Id=key,Kind="oauth",ActorKey=a.Key,Payload=JsonSerializer.Serialize(new OAuthPending(verifier,Profile(d.Mail),SecurityProtector.Hash(actor.SessionToken??a.Key))),ExpiresAt=Now.AddMinutes(10)};return true;},token);return new("Engedélyezd a küldő postafiókot a szolgáltató oldalán.",MailTransport.AuthorizationUrl(d.Mail,stateToken,challenge));
            case "oauth-complete":
                if(q.State.Length!=64||q.Code.Length is <1 or >8192)throw new DemoException("Érvénytelen OAuth-visszatérés.");var stateKey=SecurityProtector.Hash(q.State);
                if(!d.Challenges.TryGetValue(stateKey,out var pending)||pending.Kind!="oauth"||pending.ActorKey!=a.Key||pending.ExpiresAt<=Now)throw new DemoException("Az engedélyezés lejárt. Indítsd újra.",409);
                var data=JsonSerializer.Deserialize<OAuthPending>(pending.Payload)!;if(data.Profile!=Profile(d.Mail)||data.Session!=SecurityProtector.Hash(actor.SessionToken??a.Key))throw new DemoException("A beállítás vagy munkamenet megváltozott. Indítsd újra.",409);
                if(!await Claim(stateKey,"oauth",token))throw new DemoException("Az engedélyezés már felhasznált.",409);
                var result=await transport.ExchangeAsync(d.Mail,d.MailSecret,q.Code,data.Verifier,MailTransport.Callback(d.Mail),token);if(result.RefreshToken.Length==0)throw new DemoException("A szolgáltató nem adott tartós engedélyt. Engedélyezd újra a postafiókot.",409);
                await store.UpdateAsync(state=>{if(Profile(state.Mail)!=data.Profile)throw new DemoException("A levélküldő időközben változott.",409);state.RefreshToken=result.RefreshToken;state.Challenges.Remove(stateKey);Audit(state,a.Key,"mail-oauth","connected",Now);return true;},token);return new("A küldő postafiók csatlakoztatva. Ellenőrizd tesztlevéllel.");
            default: throw new DemoException("Ismeretlen levélküldési művelet.");
        }
    }
    public async Task<bool> DispatchOneAsync(CancellationToken token=default)
    {
        var snapshot=await store.ReadAsync(token);
        if(!snapshot.Outbox.Any(x=>x.Status is "queued" or "retry"&&x.AvailableAt<=Now||x.Status=="processing"&&x.LeaseUntil<=Now||x.CreatedAt<Now.AddDays(-30)))return false;
        var lease=SecurityProtector.RandomToken();var item=await store.UpdateAsync(d=>
        {
            d.Outbox.RemoveAll(x=>x.CreatedAt<Now.AddDays(-30)&&x.Status is not ("processing" or "queued" or "retry"));
            foreach(var stuck in d.Outbox.Where(x=>x.Status=="processing"&&x.LeaseUntil<=Now)){stuck.Status="unknown";stuck.Error="A küldés megszakadt; ellenőrizd a szolgáltató naplóját újraküldés előtt.";stuck.Secret="";stuck.RefreshToken="";stuck.Text="";}
            foreach(var stale in d.Outbox.Where(x=>x.ExpiresAt<=Now&&x.Status is "queued" or "retry")){stale.Status="expired";stale.Text="";stale.Secret="";stale.RefreshToken="";}
            if(d.Outbox.Any(x=>x.Status=="processing"&&x.LeaseUntil>Now))return null;
            var next=d.Outbox.FirstOrDefault(x=>x.Status is "queued" or "retry"&&x.AvailableAt<=Now&&x.ExpiresAt>Now);if(next is null)return null;
            next.Lease=lease;next.LeaseUntil=Now.AddMinutes(2);next.Status="processing";next.Attempts++;return JsonSerializer.Deserialize<SecurityMail>(JsonSerializer.Serialize(next));
        },token);if(item is null)return false;
        var oldRefresh=item.RefreshToken;string status,error="";
        try{status=(await transport.SendAsync(item,token)).Status;}catch(MailDeliveryException e){status=e.Status;error=e.Message;}
        await store.UpdateAsync(d=>
        {
            var current=d.Outbox.FirstOrDefault(x=>x.Id==item.Id&&x.Lease==lease&&x.Status=="processing");if(current is null)return false;
            if(item.RefreshToken!=oldRefresh&&item.RefreshToken.Length>0){if(d.RefreshToken==oldRefresh)d.RefreshToken=item.RefreshToken;foreach(var pending in d.Outbox.Where(x=>x.RefreshToken==oldRefresh))pending.RefreshToken=item.RefreshToken;}
            current.Status=status=="retry"&&current.Attempts>=5?"failed":status;current.Error=error;current.Lease="";current.AvailableAt=Now.AddSeconds(Math.Min(3600,Math.Pow(2,current.Attempts)*15));
            if(current.Status is not ("retry" or "synthetic")){current.Text="";current.Secret="";current.RefreshToken="";}if(current.Status=="synthetic"){current.Secret="";current.RefreshToken="";}
            return true;
        },CancellationToken.None);return true;
    }
}
