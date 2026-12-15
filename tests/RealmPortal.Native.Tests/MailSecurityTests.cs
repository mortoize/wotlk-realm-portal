using System.Text.Json;
using RealmPortal.Contracts;
using RealmPortal.Native.Security;
using Xunit;
namespace RealmPortal.Native.Tests;

public sealed class MailSecurityTests
{
    [Theory]
    [InlineData("hu")] [InlineData("en")] [InlineData("de")] [InlineData("es")] [InlineData("ru")]
    public async Task MailTestReturnsExactReceiptAndUsesSelectedTemplateLanguage(string language)
    {
        var s=new SecurityTestContext();await s.ConfigureMail("dummy");
        var settings=(await s.Service.GetMailAsync(s.Admin,Token)).Settings;
        var custom=new MailTemplate("test",language,"Selected "+language+" {server}","Exact body "+language+" {server}");
        await s.Service.SaveMailAsync(s.Admin,new(settings with{Templates=[custom]}),Token);
        var result=await s.Service.MailAsync(s.Admin,new("test","target@example.test",language),Token);
        var row=Assert.Single((await s.Store.ReadAsync(Token)).Outbox);
        Assert.Equal(row.Id,result.MessageId);Assert.Equal("queued",row.Status);
        Assert.Equal("Selected "+language+" Family WotLK",row.Subject);Assert.Equal("Exact body "+language+" Family WotLK",row.Text);
        var view=await s.Service.GetMailAsync(s.Admin,Token);Assert.Equal(30,view.Settings.Templates!.Length);
        Assert.Equal(custom,view.Settings.Templates.Single(x=>x.Kind=="test"&&x.Language==language));
        Assert.All(view.Settings.Templates.Where(x=>x.Kind!="test"||x.Language!=language),x=>Assert.Contains(x,MailTemplates.Defaults));
    }
    private static CancellationToken Token=>TestContext.Current.CancellationToken;
    [Fact]public async Task MailSettingsAreGlobalAdminOnlyAndNeverExposeSecrets()
    {var s=new SecurityTestContext();await s.ConfigureMail();await Assert.ThrowsAsync<DemoException>(()=>s.Service.GetMailAsync(s.Alice,Token));var view=await s.Service.GetMailAsync(s.Admin,Token);Assert.True(view.Settings.HasSecret);Assert.DoesNotContain("private-mail-secret",JsonSerializer.Serialize(view));await Assert.ThrowsAsync<DemoException>(()=>s.Service.GetMailAsync(s.Admin with{SecurityOnly=true},Token));}
    [Fact]public async Task MailSettingsRejectStaleRevisionAndClearCredentialsOnProviderChange()
    {var s=new SecurityTestContext();await s.ConfigureMail();var original=(await s.Service.GetMailAsync(s.Admin,Token)).Settings;var saved=await s.Service.SaveMailAsync(s.Admin,new(original with{FromName="Family"}),Token);Assert.True(saved.Settings.HasSecret);await Assert.ThrowsAsync<DemoException>(()=>s.Service.SaveMailAsync(s.Admin,new(original),Token));saved=await s.Service.SaveMailAsync(s.Admin,new(saved.Settings with{Provider="dummy"}),Token);Assert.False(saved.Settings.HasSecret);Assert.Equal("",(await s.Store.ReadAsync(Token)).MailSecret);}
    [Fact]public void MailValidationRejectsUnsafeUrlsHeadersAndUnverifiedDummyRegistration()
    {var p=new MailSettings("smtp",Host:"smtp.example.test",Username:"sender",FromAddress:"sender@example.test",PublicBaseUrl:"https://portal.example.test");Assert.Equal("https://portal.example.test",AccountSecurityService.ValidateMail(p).PublicBaseUrl);Assert.Throws<DemoException>(()=>AccountSecurityService.ValidateMail(p with{PublicBaseUrl="http://public.example.test"}));Assert.Throws<DemoException>(()=>AccountSecurityService.ValidateMail(p with{FromName="Name\r\nBcc: other@example.test"}));Assert.Throws<DemoException>(()=>AccountSecurityService.ValidateMail(p with{Transport="none"}));Assert.Throws<DemoException>(()=>AccountSecurityService.ValidateMail(p with{Provider="dummy",Policy=new(EmailRequired:true)}));}
    [Fact]public void TemplatesCoverFiveLanguagesAndRejectUnknownVariables()
    {Assert.Equal(30,MailTemplates.Defaults.Length);Assert.Equal(new[]{"de","en","es","hu","ru"},MailTemplates.Defaults.Select(x=>x.Language).Distinct().Order().ToArray());var p=new MailSettings(PublicBaseUrl:"https://portal.example.test",Templates:[new("verify-email","hu","Subject","{password} {link}")]);Assert.Throws<DemoException>(()=>AccountSecurityService.ValidateMail(p));Assert.Throws<DemoException>(()=>AccountSecurityService.ValidateMail(p with{Templates=[new("verify-email","hu","Subject","No link")]}));}
    [Fact]public async Task AcceptedMailIsNotReportedAsDeliveredAndSensitivePayloadIsRemoved()
    {var s=new SecurityTestContext();await s.ConfigureMail();await s.Service.MailAsync(s.Admin,new("test","target@example.test"),Token);Assert.Equal("queued",Assert.Single((await s.Service.GetMailAsync(s.Admin,Token)).Messages).Status);Assert.True(await s.Service.DispatchOneAsync(Token));var row=Assert.Single((await s.Store.ReadAsync(Token)).Outbox);Assert.Equal("accepted",row.Status);Assert.Equal("",row.Text);Assert.Equal("",row.Secret);Assert.Equal("t***@example.test",Assert.Single((await s.Service.GetMailAsync(s.Admin,Token)).Messages).Recipient);Assert.Single(s.Mail.Sent);}
    [Fact]public async Task TransientMailRetriesAfterBackoffAndStopsAtBound()
    {var s=new SecurityTestContext();await s.ConfigureMail();await s.Service.MailAsync(s.Admin,new("test","target@example.test"),Token);s.Mail.Outcome="retry";for(var i=1;i<=5;i++){Assert.True(await s.Service.DispatchOneAsync(Token));var row=Assert.Single((await s.Store.ReadAsync(Token)).Outbox);Assert.Equal(i,row.Attempts);if(i<5){Assert.Equal("retry",row.Status);Assert.False(await s.Service.DispatchOneAsync(Token));s.Clock.Current=row.AvailableAt;}else{Assert.Equal("failed",row.Status);Assert.Equal("",row.Secret);}}Assert.Equal(5,s.Mail.Sent.Count);}
    [Fact]public async Task AmbiguousMailIsNotAutomaticallyRetried()
    {var s=new SecurityTestContext();await s.ConfigureMail();await s.Service.MailAsync(s.Admin,new("test","target@example.test"),Token);s.Mail.Outcome="unknown";await s.Service.DispatchOneAsync(Token);s.Clock.Current=s.Clock.Current.AddHours(1);Assert.False(await s.Service.DispatchOneAsync(Token));Assert.Single(s.Mail.Sent);Assert.Equal("unknown",Assert.Single((await s.Store.ReadAsync(Token)).Outbox).Status);}
    [Fact]public async Task ExpiredMailIsNotSentAndExpiredLeaseBecomesUnknown()
    {var s=new SecurityTestContext();await s.ConfigureMail();await s.Service.MailAsync(s.Admin,new("test","target@example.test"),Token);s.Clock.Current=s.Clock.Current.AddDays(1);Assert.False(await s.Service.DispatchOneAsync(Token));Assert.Equal("expired",Assert.Single((await s.Store.ReadAsync(Token)).Outbox).Status);Assert.Empty(s.Mail.Sent);await s.Store.UpdateAsync(d=>{d.Outbox.Add(new(){Id="stuck",Status="processing",LeaseUntil=s.Clock.Current.AddSeconds(-1)});return true;},Token);Assert.False(await s.Service.DispatchOneAsync(Token));Assert.Equal("unknown",(await s.Store.ReadAsync(Token)).Outbox.Single(x=>x.Id=="stuck").Status);}
    [Fact]public async Task DummyInboxIsExplicitlySyntheticAndContainsPreview()
    {var s=new SecurityTestContext();await s.ConfigureMail("dummy");s.Mail.Outcome="synthetic";await s.Service.MailAsync(s.Admin,new("test","target@example.test"),Token);await s.Service.DispatchOneAsync(Token);var row=Assert.Single((await s.Service.GetMailAsync(s.Admin,Token)).Messages);Assert.True(row.Synthetic);Assert.Equal("synthetic",row.Status);Assert.Contains("Family WotLK",row.Preview);}
    [Fact]public async Task OAuthUsesPkceBindsStateToAdminSessionAndConsumesIt()
    {var s=new SecurityTestContext();await s.Store.UpdateAsync(d=>{d.Mail=new("gmail","oauth2",ClientId:"client-id",FromAddress:"sender@example.test",PublicBaseUrl:"https://portal.example.test");d.MailSecret="client-private";return true;},Token);var admin=s.Admin with{SessionToken="session-one"};var start=await s.Service.MailAsync(admin,new("oauth-start"),Token);var query=System.Web.HttpUtility.ParseQueryString(new Uri(start.AuthorizationUrl!).Query);Assert.Equal("S256",query["code_challenge_method"]);Assert.Equal("offline",query["access_type"]);Assert.Equal("https://portal.example.test/mail/oauth/callback",query["redirect_uri"]);await Assert.ThrowsAsync<DemoException>(()=>s.Service.MailAsync(admin with{SessionToken="other-session"},new("oauth-complete",Code:"code",State:query["state"]!),Token));await s.Service.MailAsync(admin,new("oauth-complete",Code:"code",State:query["state"]!),Token);Assert.True((await s.Service.GetMailAsync(admin,Token)).Settings.Connected);Assert.DoesNotContain("refresh-test",JsonSerializer.Serialize(await s.Service.GetMailAsync(admin,Token)));await Assert.ThrowsAsync<DemoException>(()=>s.Service.MailAsync(admin,new("oauth-complete",Code:"code",State:query["state"]!),Token));}
}
