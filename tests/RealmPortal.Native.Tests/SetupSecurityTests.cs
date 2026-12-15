using System.Security.Cryptography;
using RealmPortal.Contracts;
using RealmPortal.Native.Persistence;
using RealmPortal.Native.Security;
using Xunit;
namespace RealmPortal.Native.Tests;

public sealed class SetupSecurityTests
{
    private static CancellationToken Token=>TestContext.Current.CancellationToken;
    private sealed class Fixture:IDisposable
    {
        public string DirectoryPath{get;}=Path.Combine(Path.GetTempPath(),"realmportal-setup-tests-"+Guid.NewGuid().ToString("N"));
        public InstallationSettings Installation{get;}
        public MemorySecurityStore Store{get;}=new();public MemoryGameSecurityStore Accounts{get;}=new("test");public SecurityClock Clock{get;}=new();public SetupCoordinator Setup{get;}
        public NativeOptions Native{get;private set;}=new(){AuthDomainId="test",PortalTitle="Family"};
        public string Owner{get;}
        public Fixture(){Installation=new(DirectoryPath);Owner=Installation.IssueOwnerToken(Clock.GetUtcNow());var service=new AccountSecurityService(Store,Accounts,Clock,"Family",new RecordingMailTransport());Setup=new(Installation,()=>Native,()=>new(),Store,Accounts,service,Clock,"Dummy",()=>Native=Installation.Read().Native??Native);}
        public async Task<SetupResult> CreateAdmin(){var begun=await Setup.ExecuteAsync(Owner,new("admin-begin",Account:"FIRSTGM",Password:SecurityTestContext.Password,ConfirmPassword:SecurityTestContext.Password),Token);var e=begun.Enrollment!;return await Setup.ExecuteAsync(Owner,new("admin-confirm",Code:new OtpNet.Totp(OtpNet.Base32Encoding.ToBytes(e.Secret)).ComputeTotp(Clock.GetUtcNow().UtcDateTime),ChallengeId:e.ChallengeId),Token);}
        public void Dispose(){var resolved=Path.GetFullPath(DirectoryPath);Assert.StartsWith(Path.GetFullPath(Path.GetTempPath()),resolved,StringComparison.OrdinalIgnoreCase);Assert.StartsWith("realmportal-setup-tests-",Path.GetFileName(resolved),StringComparison.Ordinal);Directory.Delete(resolved,true);}
    }
    [Fact]public async Task PublicSetupRevealsNoConnectionsAndCannotCreateAdmin()
    {using var f=new Fixture();var status=await f.Setup.GetAsync("",Token);Assert.False(status.Authorized);Assert.Empty(status.Checks);Assert.Null(status.HasHumanAdmin);await Assert.ThrowsAsync<DemoException>(()=>f.Setup.ExecuteAsync("",new("admin-begin",Account:"ATTACKER",Password:SecurityTestContext.Password,ConfirmPassword:SecurityTestContext.Password),Token));Assert.False(await f.Accounts.HasHumanAdminAsync(Token));}
    [Fact]public async Task OwnerTokenExpiresAndCannotBeReusedAfterCompletion()
    {using var f=new Fixture();Assert.True((await f.Setup.GetAsync(f.Owner,Token)).Authorized);f.Clock.Current=f.Clock.Current.AddHours(24);Assert.False((await f.Setup.GetAsync(f.Owner,Token)).Authorized);var replacement=f.Installation.IssueOwnerToken(f.Clock.GetUtcNow());Assert.NotEqual(f.Owner,replacement);Assert.True((await f.Setup.GetAsync(replacement,Token)).Authorized);}
    [Fact]public async Task FirstAdminReceivesNoAccountOrRoleBeforeTotpProof()
    {using var f=new Fixture();var begin=await f.Setup.ExecuteAsync(f.Owner,new("admin-begin",Account:"FIRSTGM",Password:SecurityTestContext.Password,ConfirmPassword:SecurityTestContext.Password),Token);Assert.NotNull(begin.Enrollment);Assert.Null(await f.Accounts.FindAsync("FIRSTGM",Token));var actual=new OtpNet.Totp(OtpNet.Base32Encoding.ToBytes(begin.Enrollment.Secret)).ComputeTotp(f.Clock.GetUtcNow().UtcDateTime);await Assert.ThrowsAsync<DemoException>(()=>f.Setup.ExecuteAsync(f.Owner,new("admin-confirm",Code:actual=="000000"?"999999":"000000",ChallengeId:begin.Enrollment.ChallengeId),Token));Assert.False(await f.Accounts.HasHumanAdminAsync(Token));}
    [Fact]public async Task VerifiedFirstAdminIsActualGlobalWotlkAccountWithRecovery()
    {using var f=new Fixture();var r=await f.CreateAdmin();var a=(await f.Accounts.FindAsync("FIRSTGM",Token))!;Assert.True(a.GlobalAdmin);Assert.True(a.PasswordMatches(SecurityTestContext.Password));Assert.NotNull(a.Totp);Assert.Equal(10,r.RecoveryCodes!.Length);Assert.Equal("ready",r.Status.Checks.Single(x=>x.Key=="protection").State);await Assert.ThrowsAsync<DemoException>(()=>f.Setup.ExecuteAsync(f.Owner,new("admin-begin",Account:"SECONDGM",Password:SecurityTestContext.Password,ConfirmPassword:SecurityTestContext.Password),Token));}
    [Fact]public async Task TechnicalSoapAccountDoesNotCountAsHumanOwner()
    {using var f=new Fixture();f.Accounts.Seed(9,"SOAP",SecurityTestContext.Password,true,technical:true);var status=await f.Setup.GetAsync(f.Owner,Token);Assert.False(status.HasHumanAdmin);await f.CreateAdmin();Assert.True((await f.Accounts.FindAsync("FIRSTGM",Token))!.GlobalAdmin);}
    [Fact]public async Task ExistingGmIsReusedOnlyAfterPasswordAndTotpProof()
    {using var f=new Fixture();var key=RandomNumberGenerator.GetBytes(20);f.Accounts.Seed(42,"EXISTING",SecurityTestContext.Password,true,factor:key);await Assert.ThrowsAsync<DemoException>(()=>f.Setup.ExecuteAsync(f.Owner,new("admin-existing",Account:"EXISTING",Password:"wrong",Code:new OtpNet.Totp(key).ComputeTotp(f.Clock.GetUtcNow().UtcDateTime)),Token));var r=await f.Setup.ExecuteAsync(f.Owner,new("admin-existing",Account:"EXISTING",Password:SecurityTestContext.Password,Code:new OtpNet.Totp(key).ComputeTotp(f.Clock.GetUtcNow().UtcDateTime)),Token);Assert.Equal("ready",r.Status.Checks.Single(x=>x.Key=="protection").State);Assert.Equal("42",(await f.Store.ReadAsync(Token)).SetupAdminId);Assert.Null(await f.Accounts.FindAsync("FIRSTGM",Token));}
    [Fact]public async Task SetupCanFinishWithoutEmailAndClosesInstaller()
    {using var f=new Fixture();await f.CreateAdmin();await Assert.ThrowsAsync<DemoException>(()=>f.Setup.ExecuteAsync(f.Owner,new("complete"),Token));await f.Setup.ExecuteAsync(f.Owner,new("basics",PublicBaseUrl:"https://portal.example.test",PortalTitle:"Family test",TimeZone:"Europe/Budapest"),Token);var finish=await f.Setup.ExecuteAsync(f.Owner,new("complete"),Token);Assert.True(finish.Status.Complete);Assert.False((await f.Setup.GetAsync(f.Owner,Token)).Authorized);Assert.Throws<InvalidOperationException>(()=>f.Installation.IssueOwnerToken(f.Clock.GetUtcNow()));Assert.True((await f.Store.ReadAsync(Token)).SetupComplete);}
    [Fact]public void InstallationPersistsEncryptedSettingsAndResumesOwnerProof()
    {using var f=new Fixture();f.Installation.Update(v=>v.Native=new(){ConnectionString="Server=mysql;Password=private-db-password"});var reopened=new InstallationSettings(f.DirectoryPath);Assert.True(reopened.Authorize(f.Owner,f.Clock.GetUtcNow()));Assert.Contains("private-db-password",reopened.Read().Native!.ConnectionString);Assert.DoesNotContain("private-db-password",File.ReadAllText(Path.Combine(f.DirectoryPath,"installation.enc")));}
    [Fact]public async Task MissingNativeConnectionsAreUnavailableNotNoAdmin()
    {using var f=new Fixture();var native=new NativeOptions{ConnectionString="Server=127.0.0.1;Port=1;User=unavailable;ConnectionTimeout=1",AuthDatabase="not_connected"};var accounts=new MySqlGameSecurityStore(()=>native,()=>[]);var service=new AccountSecurityService(f.Store,accounts,f.Clock,"Family",new RecordingMailTransport());var setup=new SetupCoordinator(f.Installation,()=>native,()=>new PortalDataOptions(),f.Store,accounts,service,f.Clock,"Native",()=>{});var status=await setup.GetAsync(f.Owner,Token);Assert.Null(status.HasHumanAdmin);Assert.Equal("unavailable",status.Checks.Single(x=>x.Key=="admin").State);Assert.Equal("unavailable",status.Checks.Single(x=>x.Key=="wotlk").State);Assert.False(status.Complete);}
}
