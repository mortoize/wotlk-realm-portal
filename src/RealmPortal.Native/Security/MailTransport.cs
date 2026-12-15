using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using MailKit.Security;
using MimeKit;
using RealmPortal.Contracts;

namespace RealmPortal.Native.Security;

public sealed record MailDelivery(string Status,string Reference="");
public sealed class MailDeliveryException(string status,string message):Exception(message){public string Status {get;}=status;}
public sealed record OAuthTokens(string AccessToken,string RefreshToken);
public interface IMailTransport
{
    Task<MailDelivery> SendAsync(SecurityMail message,CancellationToken token=default);
    Task ProbeAsync(MailSettings settings,string secret,string refresh,CancellationToken token=default);
    Task<OAuthTokens> ExchangeAsync(MailSettings settings,string secret,string code,string verifier,string redirectUri,CancellationToken token=default);
}

public sealed class MailTransport(HttpClient http) : IMailTransport
{
    private static bool Microsoft(MailSettings p)=>p.Provider=="microsoft365"||p.Authentication.StartsWith("microsoft-",StringComparison.Ordinal);
    private static bool OAuth(MailSettings p)=>p.Provider is "microsoft365" or "gmail"||p.Authentication is "microsoft-oauth" or "microsoft-app" or "google-oauth";
    public static string Callback(MailSettings p)=>p.PublicBaseUrl.TrimEnd('/')+"/mail/oauth/callback";
    public static string TokenEndpoint(MailSettings p)=>Microsoft(p)?"https://login.microsoftonline.com/"+Uri.EscapeDataString(p.TenantId)+"/oauth2/v2.0/token":"https://oauth2.googleapis.com/token";
    public static string AuthorizationUrl(MailSettings p,string state,string challenge)
    {
        var endpoint=Microsoft(p)?"https://login.microsoftonline.com/"+Uri.EscapeDataString(p.TenantId)+"/oauth2/v2.0/authorize":"https://accounts.google.com/o/oauth2/v2/auth";
        var scope=Microsoft(p)?p.Provider=="microsoft365"?"offline_access https://graph.microsoft.com/Mail.Send":"offline_access https://outlook.office.com/SMTP.Send":p.Provider=="gmail"?"https://www.googleapis.com/auth/gmail.send":"https://mail.google.com/";
        return endpoint+"?"+Form(new(){{"client_id",p.ClientId},{"redirect_uri",Callback(p)},{"response_type","code"},{"scope",scope},{"state",state},{"code_challenge",challenge},{"code_challenge_method","S256"},{"access_type","offline"},{"prompt",Microsoft(p)?"select_account":"consent"}});
    }
    private static string Form(Dictionary<string,string> values)=>string.Join('&',values.Select(x=>Uri.EscapeDataString(x.Key)+"="+Uri.EscapeDataString(x.Value)));
    private async Task<OAuthTokens> Tokens(MailSettings p,string secret,Dictionary<string,string> fields,CancellationToken token)
    {
        fields["client_id"]=p.ClientId;fields["client_secret"]=secret;
        using var request=new HttpRequestMessage(HttpMethod.Post,TokenEndpoint(p)){Content=new FormUrlEncodedContent(fields)};
        using var response=await http.SendAsync(request,token);
        if(!response.IsSuccessStatusCode)throw new MailDeliveryException((int)response.StatusCode>=500||response.StatusCode==HttpStatusCode.TooManyRequests?"retry":"failed","A levélküldő engedélyezése sikertelen. Ellenőrizd a jogosultságokat, vagy csatlakoztasd újra a postafiókot.");
        try
        {
            using var json=JsonDocument.Parse(await response.Content.ReadAsStringAsync(token));
            if(!json.RootElement.TryGetProperty("access_token",out var access)||access.ValueKind!=JsonValueKind.String||string.IsNullOrEmpty(access.GetString()))throw new MailDeliveryException("failed","A levélküldő nem adott érvényes hozzáférést.");
            return new(access.GetString()!,json.RootElement.TryGetProperty("refresh_token",out var refresh)&&refresh.ValueKind==JsonValueKind.String?refresh.GetString()??"":"");
        }
        catch(JsonException){throw new MailDeliveryException("retry","A levélküldő nem adott érvényes hozzáférést.");}
    }
    public Task<OAuthTokens> ExchangeAsync(MailSettings p,string secret,string code,string verifier,string redirectUri,CancellationToken token=default)=>Tokens(p,secret,new(){{"grant_type","authorization_code"},{"code",code},{"code_verifier",verifier},{"redirect_uri",redirectUri}},token);
    private async Task<string> Access(SecurityMail m,CancellationToken token)
    {
        var p=m.Profile;var app=p.Authentication is "client-credentials" or "microsoft-app";
        var fields=app?new Dictionary<string,string>{{"grant_type","client_credentials"},{"scope",p.Provider=="microsoft365"?"https://graph.microsoft.com/.default":"https://outlook.office365.com/.default"}}:new(){{"grant_type","refresh_token"},{"refresh_token",m.RefreshToken}};
        var result=await Tokens(p,m.Secret,fields,token);if(result.RefreshToken.Length>0)m.RefreshToken=result.RefreshToken;return result.AccessToken;
    }
    public async Task ProbeAsync(MailSettings p,string secret,string refresh,CancellationToken token=default)
    {
        try
        {
        if(p.Provider=="dummy")return;if(p.Provider=="disabled")throw new MailDeliveryException("failed","Válassz levélküldőt.");
        if(p.Provider is "microsoft365" or "gmail"){await Access(new(){Profile=p,Secret=secret,RefreshToken=refresh},token);return;}
        using var smtp=new MailKit.Net.Smtp.SmtpClient();await Connect(smtp,p,token);try{await Authenticate(smtp,new(){Profile=p,Secret=secret,RefreshToken=refresh},token);}finally{await smtp.DisconnectAsync(true,token);}
        }
        catch(MailDeliveryException){throw;}
        catch(MailKit.Security.AuthenticationException){throw new MailDeliveryException("failed","A levélküldő hitelesítése sikertelen.");}
        catch(Exception e)when(e is HttpRequestException or IOException or OperationCanceledException or MailKit.ProtocolException){throw new MailDeliveryException("retry","A levélküldő átmenetileg nem érhető el.");}
    }
    private static Task Connect(MailKit.Net.Smtp.SmtpClient smtp,MailSettings p,CancellationToken token)=>smtp.ConnectAsync(p.Host,p.Port,p.Transport=="tls"?SecureSocketOptions.SslOnConnect:SecureSocketOptions.StartTls,token);
    private async Task Authenticate(MailKit.Net.Smtp.SmtpClient smtp,SecurityMail m,CancellationToken token)
    {if(OAuth(m.Profile))await smtp.AuthenticateAsync(new SaslMechanismOAuth2(m.Profile.Username,await Access(m,token)),token);else await smtp.AuthenticateAsync(m.Profile.Username,m.Secret,token);}
    private static MimeMessage Mime(SecurityMail m)
    {
        var p=m.Profile;var mail=new MimeMessage();mail.From.Add(new MailboxAddress(p.FromName,p.FromAddress));mail.To.Add(MailboxAddress.Parse(m.Recipient));if(p.ReplyTo.Length>0)mail.ReplyTo.Add(MailboxAddress.Parse(p.ReplyTo));mail.Subject=m.Subject;mail.MessageId=m.Id+"@realmportal.invalid";
        mail.Body=new BodyBuilder{TextBody=m.Text,HtmlBody=Html(m.Text)}.ToMessageBody();return mail;
    }
    private static string Html(string text)=>"<html><body><p>"+System.Text.RegularExpressions.Regex.Replace(WebUtility.HtmlEncode(text),@"https?://[^\s<>]+",m=>"<a href=\""+m.Value+"\">"+m.Value+"</a>").Replace("\n","<br>")+"</p></body></html>";
    public async Task<MailDelivery> SendAsync(SecurityMail m,CancellationToken token=default)
    {
        if(m.Profile.Provider=="dummy")return new("synthetic");if(m.Profile.Provider=="disabled")throw new MailDeliveryException("failed","A levélküldés nincs beállítva.");
        var sending=false;
        try
        {
            if(m.Profile.Provider is "microsoft365" or "gmail")
            {
                var access=await Access(m,token);using var request=new HttpRequestMessage(HttpMethod.Post,m.Profile.Provider=="gmail"?"https://gmail.googleapis.com/gmail/v1/users/me/messages/send":"https://graph.microsoft.com/v1.0/"+(m.Profile.Authentication=="client-credentials"?"users/"+Uri.EscapeDataString(m.Profile.FromAddress):"me")+"/sendMail");
                request.Headers.Authorization=new("Bearer",access);
                if(m.Profile.Provider=="gmail"){using var mime=Mime(m);using var output=new MemoryStream();await mime.WriteToAsync(output,token);request.Content=JsonContent.Create(new{raw=Convert.ToBase64String(output.ToArray()).TrimEnd('=').Replace('+','-').Replace('/','_')});}
                else request.Content=JsonContent.Create(new{message=new{subject=m.Subject,body=new{contentType="HTML",content=Html(m.Text)},from=new{emailAddress=new{address=m.Profile.FromAddress,name=m.Profile.FromName}},toRecipients=new[]{new{emailAddress=new{address=m.Recipient}}},replyTo=m.Profile.ReplyTo.Length>0?new[]{new{emailAddress=new{address=m.Profile.ReplyTo}}}:[]},saveToSentItems=true});
                sending=true;using var response=await http.SendAsync(request,token);
                if(response.IsSuccessStatusCode)return new("accepted");
                throw new MailDeliveryException(response.StatusCode==HttpStatusCode.TooManyRequests?"retry":(int)response.StatusCode>=500?"unknown":"failed",response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden?"A levélküldő hozzáférése lejárt vagy nem engedélyezett. Csatlakoztasd újra.":"A levélküldő nem fogadta el az üzenetet.");
            }
            using var smtp=new MailKit.Net.Smtp.SmtpClient();await Connect(smtp,m.Profile,token);await Authenticate(smtp,m,token);using var mail=Mime(m);sending=true;
            try{await smtp.SendAsync(new MailKit.SendRequest(mail),token);}catch(MailKit.Net.Smtp.SmtpCommandException e){throw new MailDeliveryException((int)e.StatusCode<500?"retry":"failed","Az SMTP-szerver elutasította az üzenetet.");}
            try{await smtp.DisconnectAsync(true,token);}catch(Exception e)when(e is IOException or OperationCanceledException or MailKit.ProtocolException){}
            return new("accepted");
        }
        catch(MailDeliveryException){throw;}
        catch(Exception e)when(e is HttpRequestException or IOException or OperationCanceledException or MailKit.ProtocolException){throw new MailDeliveryException(sending?"unknown":"retry",sending?"A küldés eredménye bizonytalan. Ellenőrizd a szolgáltató naplóját újraküldés előtt.":"A levélküldő átmenetileg nem érhető el.");}
        catch(MailKit.Security.AuthenticationException){throw new MailDeliveryException("failed","A levélküldő hitelesítése sikertelen.");}
    }
}
