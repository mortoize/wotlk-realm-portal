using System.Net;
using System.Text;
using System.Text.Json;
using MimeKit;
using RealmPortal.Native.Security;
using RealmPortal.Contracts;
using Xunit;
namespace RealmPortal.Native.Tests;

public sealed class MailTransportTests
{
    private static CancellationToken Token=>TestContext.Current.CancellationToken;
    private sealed record Call(string Url,string Body,string? Bearer);
    private sealed class Handler(Func<int,Call,HttpResponseMessage> respond):HttpMessageHandler
    {
        public List<Call> Calls{get;}=[];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
        {var call=new Call(request.RequestUri!.AbsoluteUri,request.Content is null?"":await request.Content.ReadAsStringAsync(token),request.Headers.Authorization?.Parameter);Calls.Add(call);return respond(Calls.Count,call);}
    }
    private static HttpResponseMessage Reply(HttpStatusCode code,string body="{}")=>new(code){Content=new StringContent(body,Encoding.UTF8,"application/json")};
    private static SecurityMail Message(string provider="microsoft365")=>new(){Id="test-message",Recipient="target@example.test",Subject="Test subject",Text="<script>unsafe</script>\nhttps://portal.example.test/account/email#token=TEST",Profile=new(provider,provider=="gmail"?"oauth2":"client-credentials",FromAddress:"sender@example.test",FromName:"Family",TenantId:"tenant-id",ClientId:"client-id",PublicBaseUrl:"https://portal.example.test"),Secret="test-client-secret",RefreshToken="old-refresh"};
    [Fact]public async Task MicrosoftGraphUsesMailboxScopedEndpointAndReportsAccepted()
    {using var handler=new Handler((i,_)=>i==1?Reply(HttpStatusCode.OK,"{\"access_token\":\"access-value\"}"):Reply(HttpStatusCode.Accepted));using var http=new HttpClient(handler);var result=await new MailTransport(http).SendAsync(Message(),Token);Assert.Equal("accepted",result.Status);Assert.Equal(2,handler.Calls.Count);var grant=System.Web.HttpUtility.ParseQueryString(handler.Calls[0].Body);Assert.Equal("client_credentials",grant["grant_type"]);Assert.Equal("https://graph.microsoft.com/.default",grant["scope"]);Assert.Equal("https://graph.microsoft.com/v1.0/users/sender%40example.test/sendMail",handler.Calls[1].Url);Assert.Equal("access-value",handler.Calls[1].Bearer);using var payload=JsonDocument.Parse(handler.Calls[1].Body);Assert.Equal("target@example.test",payload.RootElement.GetProperty("message").GetProperty("toRecipients")[0].GetProperty("emailAddress").GetProperty("address").GetString());}
    [Fact]public async Task GmailRefreshesOAuthAndSendsSafeMimeWithoutChangingAccountLogin()
    {using var handler=new Handler((i,_)=>i==1?Reply(HttpStatusCode.OK,"{\"access_token\":\"access-value\",\"refresh_token\":\"new-refresh\"}"):Reply(HttpStatusCode.OK,"{\"id\":\"mail-id\"}"));using var http=new HttpClient(handler);var message=Message("gmail");Assert.Equal("accepted",(await new MailTransport(http).SendAsync(message,Token)).Status);Assert.Equal("new-refresh",message.RefreshToken);var grant=System.Web.HttpUtility.ParseQueryString(handler.Calls[0].Body);Assert.Equal("refresh_token",grant["grant_type"]);Assert.Equal("old-refresh",grant["refresh_token"]);Assert.Equal("https://gmail.googleapis.com/gmail/v1/users/me/messages/send",handler.Calls[1].Url);using var json=JsonDocument.Parse(handler.Calls[1].Body);var raw=json.RootElement.GetProperty("raw").GetString()!.Replace('-','+').Replace('_','/');raw=raw.PadRight((raw.Length+3)/4*4,'=');using var mime=await MimeMessage.LoadAsync(new MemoryStream(Convert.FromBase64String(raw)),Token);Assert.Equal("target@example.test",Assert.Single(mime.To.Mailboxes).Address);Assert.Contains("<script>unsafe</script>",mime.TextBody);Assert.DoesNotContain("<script>",mime.HtmlBody);Assert.Contains("&lt;script&gt;",mime.HtmlBody);Assert.Contains("#token=TEST",mime.TextBody);}
    [Fact]public async Task OAuthRejectionIsSanitizedAndNeverAttemptsMessageSend()
    {using var handler=new Handler((_,_)=>Reply(HttpStatusCode.BadRequest,"{\"error\":\"invalid_grant\",\"error_description\":\"private-provider-detail\"}"));using var http=new HttpClient(handler);var error=await Assert.ThrowsAsync<MailDeliveryException>(()=>new MailTransport(http).SendAsync(Message(),Token));Assert.Equal("failed",error.Status);Assert.DoesNotContain("private-provider-detail",error.Message);Assert.Single(handler.Calls);}
    [Fact]public async Task GraphRateLimitRetriesButServerFailureIsAmbiguous()
    {foreach(var status in new[]{HttpStatusCode.TooManyRequests,HttpStatusCode.InternalServerError}){using var handler=new Handler((i,_)=>i==1?Reply(HttpStatusCode.OK,"{\"access_token\":\"access\"}"):Reply(status));using var http=new HttpClient(handler);var error=await Assert.ThrowsAsync<MailDeliveryException>(()=>new MailTransport(http).SendAsync(Message(),Token));Assert.Equal(status==HttpStatusCode.TooManyRequests?"retry":"unknown",error.Status);}}
    [Fact]public async Task ProbeAuthorizesWithoutSendingAnEmail()
    {using var handler=new Handler((_,_)=>Reply(HttpStatusCode.OK,"{\"access_token\":\"access\"}"));using var http=new HttpClient(handler);var m=Message();await new MailTransport(http).ProbeAsync(m.Profile,m.Secret,m.RefreshToken,Token);Assert.Single(handler.Calls);Assert.EndsWith("/token",handler.Calls[0].Url);}
    [Fact]public async Task DummyTransportNeverTouchesTheNetwork()
    {using var handler=new Handler((_,_)=>throw new InvalidOperationException("Network must not be used"));using var http=new HttpClient(handler);var m=Message();m.Profile=m.Profile with{Provider="dummy"};Assert.Equal("synthetic",(await new MailTransport(http).SendAsync(m,Token)).Status);await new MailTransport(http).ProbeAsync(m.Profile,m.Secret,m.RefreshToken,Token);Assert.Empty(handler.Calls);}
}
