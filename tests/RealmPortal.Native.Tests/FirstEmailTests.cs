using System.Text.RegularExpressions;
using RealmPortal.Contracts;
using RealmPortal.Native.Security;
using Xunit;

namespace RealmPortal.Native.Tests;

public sealed class FirstEmailTests
{
    private static CancellationToken Token=>TestContext.Current.CancellationToken;
    private static string Link(SecurityDocument d)=>Regex.Match(d.Outbox.Last().Text,@"token=([A-F0-9]{64})").Groups[1].Value;
    [Fact]public async Task InspectFirstEmailLinkLeavesItUsableForExplicitConfirmation()
    {
        var s=new SecurityTestContext();s.Accounts.Seed(1,"ALICE",SecurityTestContext.Password,email:"");await s.ConfigureMail();
        await s.Service.ExecuteAsync(s.Alice,new(SecurityAction.ChangeEmail,SecurityTestContext.Password,Email:"first@example.test"),Token);
        var pending=await s.Store.ReadAsync(Token);var token=Link(pending);
        for(var i=0;i<2;i++)Assert.Equal("verify",(await s.Service.PublicEmailAsync(new("inspect",Token:token),Token)).Message);
        Assert.Equal(pending.Revision,(await s.Store.ReadAsync(Token)).Revision);Assert.Equal("",(await s.Accounts.FindIdAsync("1",Token))!.Email);
        await s.Service.PublicEmailAsync(new("confirm",Token:token),Token);
        Assert.Equal("first@example.test",(await s.Accounts.FindIdAsync("1",Token))!.Email);Assert.True((await s.Service.GetAsync(s.Alice,Token)).EmailVerified);
        await Assert.ThrowsAsync<DemoException>(()=>s.Service.PublicEmailAsync(new("confirm",Token:token),Token));
    }
    [Fact]public async Task FirstOwnEmailStaysPendingAcrossReloadUntilOneTimeConfirmation()
    {
        var s=new SecurityTestContext();s.Accounts.Seed(1,"ALICE",SecurityTestContext.Password,email:"");await s.ConfigureMail();
        var before=await s.Service.GetAsync(s.Alice,Token);Assert.Equal("",before.Email);Assert.True(before.EmailVerificationAvailable);
        await s.Service.ExecuteAsync(s.Alice,new(SecurityAction.ChangeEmail,SecurityTestContext.Password,Email:"first@example.test",Language:"de"),Token);
        var pending=await s.Service.GetAsync(s.Alice,Token);Assert.Equal("",pending.Email);Assert.Equal("first@example.test",pending.PendingEmail);Assert.Equal(s.Clock.Current.AddHours(24),pending.PendingEmailExpiresAt);Assert.False(pending.EmailVerified);
        Assert.Equal("",(await s.Accounts.FindIdAsync("1",Token))!.Email);Assert.Equal("",(await s.Service.GetAsync(s.Admin,Token)).PendingEmail);
        var reloaded=new AccountSecurityService(s.Store,s.Accounts,s.Clock,"Family WotLK",s.Mail);Assert.Equal("first@example.test",(await reloaded.GetAsync(s.Alice,Token)).PendingEmail);
        var d=await s.Store.ReadAsync(Token);var token=Link(d);Assert.Equal("first@example.test",d.Outbox.Last().Recipient);Assert.Equal("Bestätige deine E-Mail-Adresse: https://portal.example.test/account/email#token="+token+"\nDieser Link ist 24 Stunden gültig. Ignoriere ihn, wenn du ihn nicht angefordert hast.",d.Outbox.Last().Text);
        await reloaded.PublicEmailAsync(new("confirm",Token:token),Token);var completed=await reloaded.GetAsync(s.Alice,Token);Assert.Equal("first@example.test",completed.Email);Assert.True(completed.EmailVerified);Assert.Equal("",completed.PendingEmail);
        await Assert.ThrowsAsync<DemoException>(()=>reloaded.PublicEmailAsync(new("confirm",Token:token),Token));
    }
    [Fact]public async Task NewPendingEmailInvalidatesPreviousLinkWithoutChangingTheNativeAddress()
    {
        var s=new SecurityTestContext();s.Accounts.Seed(1,"ALICE",SecurityTestContext.Password,email:"");await s.ConfigureMail();
        await s.Service.ExecuteAsync(s.Alice,new(SecurityAction.ChangeEmail,SecurityTestContext.Password,Email:"old@example.test"),Token);var old=Link(await s.Store.ReadAsync(Token));
        await s.Service.ExecuteAsync(s.Alice,new(SecurityAction.ChangeEmail,SecurityTestContext.Password,Email:"new@example.test"),Token);var current=Link(await s.Store.ReadAsync(Token));
        await Assert.ThrowsAsync<DemoException>(()=>s.Service.PublicEmailAsync(new("confirm",Token:old),Token));Assert.Equal("",(await s.Accounts.FindIdAsync("1",Token))!.Email);Assert.Equal("new@example.test",(await s.Service.GetAsync(s.Alice,Token)).PendingEmail);
        await s.Service.PublicEmailAsync(new("confirm",Token:current),Token);Assert.Equal("new@example.test",(await s.Accounts.FindIdAsync("1",Token))!.Email);
    }
    [Theory][InlineData("disabled")][InlineData("dummy")]
    public async Task FirstEmailNeedsRealMailProviderAndValidOwnPassword(string provider)
    {
        var s=new SecurityTestContext();s.Accounts.Seed(1,"ALICE",SecurityTestContext.Password,email:"");await s.ConfigureMail(provider);
        Assert.False((await s.Service.GetAsync(s.Alice,Token)).EmailVerificationAvailable);
        await Assert.ThrowsAsync<DemoException>(()=>s.Service.ExecuteAsync(s.Alice,new(SecurityAction.ChangeEmail,SecurityTestContext.Password,Email:"first@example.test"),Token));Assert.Empty((await s.Store.ReadAsync(Token)).Outbox);
        await s.ConfigureMail();await Assert.ThrowsAsync<DemoException>(()=>s.Service.ExecuteAsync(s.Alice,new(SecurityAction.ChangeEmail,"wrong-password",Email:"first@example.test"),Token));Assert.Empty((await s.Store.ReadAsync(Token)).Outbox);
    }
    [Fact]public async Task FirstEmailWithTotpRequiresAFreshCodeAndDoesNotReuseLoginProof()
    {
        var s=new SecurityTestContext();s.Accounts.Seed(1,"ALICE",SecurityTestContext.Password,email:"");await s.ConfigureMail();var enrolled=await s.Enroll();
        var secret=OtpNet.Base32Encoding.ToBytes(enrolled.Enrollment.Secret);
        await Assert.ThrowsAsync<DemoException>(()=>s.Service.ExecuteAsync(s.Alice,new(SecurityAction.ChangeEmail,SecurityTestContext.Password,s.Code(secret),Email:"first@example.test"),Token));
        s.Clock.Next();await s.Service.ExecuteAsync(s.Alice,new(SecurityAction.ChangeEmail,SecurityTestContext.Password,s.Code(secret),Email:"first@example.test"),Token);Assert.Equal("first@example.test",(await s.Service.GetAsync(s.Alice,Token)).PendingEmail);
    }
    [Theory][InlineData(false)][InlineData(true)]
    public async Task ExpiredOrCredentialStaleFirstEmailLinkCannotWriteNativeEmail(bool credentialsChanged)
    {
        var s=new SecurityTestContext();s.Accounts.Seed(1,"ALICE",SecurityTestContext.Password,email:"");await s.ConfigureMail();await s.Service.ExecuteAsync(s.Alice,new(SecurityAction.ChangeEmail,SecurityTestContext.Password,Email:"first@example.test"),Token);var token=Link(await s.Store.ReadAsync(Token));
        if(credentialsChanged)s.Accounts.Seed(1,"ALICE","ChangedPass1!",email:"");else s.Clock.Current=s.Clock.Current.AddHours(24);
        Assert.Equal("",(await s.Service.GetAsync(s.Alice,Token)).PendingEmail);await Assert.ThrowsAsync<DemoException>(()=>s.Service.PublicEmailAsync(new("confirm",Token:token),Token));Assert.Equal("",(await s.Accounts.FindIdAsync("1",Token))!.Email);
    }
}
