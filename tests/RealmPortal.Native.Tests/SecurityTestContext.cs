using Xunit;
using System.Security.Cryptography;
using RealmPortal.Contracts;
using RealmPortal.Native.Security;
namespace RealmPortal.Native.Tests;

internal sealed class SecurityClock:TimeProvider
{
    public DateTimeOffset Current {get;set;}=new(2026,12,15,12,0,0,TimeSpan.Zero);
    public override DateTimeOffset GetUtcNow()=>Current;
    public void Next()=>Current=Current.AddSeconds(31);
}
internal sealed class RecordingMailTransport:IMailTransport
{
    public List<SecurityMail> Sent {get;}=[];
    public string Outcome {get;set;}="accepted";
    public bool FailProbe {get;set;}
    public Task<MailDelivery> SendAsync(SecurityMail message,CancellationToken token=default){Sent.Add(message);if(Outcome is "retry" or "failed" or "unknown")throw new MailDeliveryException(Outcome,"Transport test result");return Task.FromResult(new MailDelivery(Outcome));}
    public Task ProbeAsync(MailSettings settings,string secret,string refresh,CancellationToken token=default)=>FailProbe?Task.FromException(new MailDeliveryException("failed","Probe failed")):Task.CompletedTask;
    public Task<OAuthTokens> ExchangeAsync(MailSettings settings,string secret,string code,string verifier,string redirectUri,CancellationToken token=default)=>Task.FromResult(new OAuthTokens("access-test","refresh-test"));
}
internal sealed class SecurityTestContext
{
    public MemorySecurityStore Store {get;}=new();public MemoryGameSecurityStore Accounts {get;}=new("test");public SecurityClock Clock {get;}=new();public RecordingMailTransport Mail {get;}=new();
    public AccountSecurityService Service {get;}
    public PortalActor Alice {get;}=new("test","1","ALICE",false);
    public PortalActor Admin {get;}=new("test","2","ADMIN",true);
    public byte[] AdminSecret {get;}=RandomNumberGenerator.GetBytes(20);
    public const string Password="TestPassword1!";
    public SecurityTestContext(){Accounts.Seed(1,"ALICE",Password,email:"alice@example.test");Accounts.Seed(2,"ADMIN",Password,true,"admin@example.test",AdminSecret);Service=new(Store,Accounts,Clock,"Family WotLK",Mail);}
    public string Code(byte[] secret)=>new OtpNet.Totp(secret).ComputeTotp(Clock.GetUtcNow().UtcDateTime);
    public async Task<(TotpEnrollment Enrollment,string[] Recovery)> Enroll(PortalActor? actor=null)
    {actor??=Alice;var started=await Service.ExecuteAsync(actor,new(SecurityAction.BeginTotp,Password,actor.IsAdmin?Code(AdminSecret):""), token:TestContext.Current.CancellationToken);var e=started.Enrollment!;var result=await Service.ExecuteAsync(actor,new(SecurityAction.ConfirmTotp,Code:Code(OtpNet.Base32Encoding.ToBytes(e.Secret)),ChallengeId:e.ChallengeId), token:TestContext.Current.CancellationToken);return(e,result.RecoveryCodes!);}
    public Task ConfigureMail(string provider="smtp",bool requireEmail=false)=>Store.UpdateAsync(d=>{d.Mail=new(provider,Host:"smtp.example.test",Username:"sender",FromAddress:"sender@example.test",PublicBaseUrl:"https://portal.example.test",Policy:new(EmailRequired:requireEmail));d.MailSecret="private-mail-secret";return true;}, token:TestContext.Current.CancellationToken);
    public async Task VerifiedAlice(){var a=(await Accounts.FindIdAsync("1", token:TestContext.Current.CancellationToken))!;await Store.UpdateAsync(d=>{d.Factors[a.Key]=new(){Fingerprint=a.FactorFingerprint,VerifiedEmail=a.Email};return true;}, token:TestContext.Current.CancellationToken);}
}
