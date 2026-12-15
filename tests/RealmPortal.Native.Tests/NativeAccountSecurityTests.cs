using MySqlConnector;
using RealmPortal.Contracts;
using RealmPortal.Native.Security;
using Xunit;
namespace RealmPortal.Native.Tests;

[Collection("PortalMySql")]
public sealed class NativeAccountSecurityTests
{
    private static CancellationToken Token=>TestContext.Current.CancellationToken;
    private static async Task<(MySqlGameSecurityStore Accounts,NativeOptions Native,string Connection)> Setup()
    {
        var connection=SecurityPersistenceTests.Options().ConnectionString;await using var c=new MySqlConnection(connection);await c.OpenAsync(Token);
        string[] statements=[
            "CREATE TABLE IF NOT EXISTS account(id INT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,username VARCHAR(32) NOT NULL UNIQUE,salt BINARY(32),verifier BINARY(32),totp_secret VARBINARY(128) NULL,email VARCHAR(255) NOT NULL DEFAULT '',reg_mail VARCHAR(255) NOT NULL DEFAULT '',expansion TINYINT NOT NULL DEFAULT 2,joindate DATETIME,session_key VARBINARY(40) NULL,locked TINYINT NOT NULL DEFAULT 0,last_ip VARCHAR(45) NOT NULL DEFAULT '127.0.0.1')",
            "CREATE TABLE IF NOT EXISTS account_access(id INT UNSIGNED NOT NULL,gmlevel TINYINT NOT NULL,RealmID INT NOT NULL,PRIMARY KEY(id,RealmID))",
            "CREATE TABLE IF NOT EXISTS realmlist(id INT NOT NULL PRIMARY KEY)",
            "CREATE TABLE IF NOT EXISTS realmcharacters(realmid INT NOT NULL,acctid INT UNSIGNED NOT NULL,numchars INT NOT NULL,PRIMARY KEY(realmid,acctid))",
            "CREATE TABLE IF NOT EXISTS account_banned(id INT UNSIGNED NOT NULL,active TINYINT NOT NULL,bandate BIGINT NOT NULL,unbandate BIGINT NOT NULL)",
            "CREATE TABLE IF NOT EXISTS secret_digest(id INT PRIMARY KEY,digest VARCHAR(200) NOT NULL)",
            "CREATE TABLE IF NOT EXISTS ip_banned(ip VARCHAR(45),bandate BIGINT,unbandate BIGINT)",
            "DELETE FROM secret_digest","DELETE FROM account_access","DELETE FROM realmcharacters","DELETE FROM account_banned","DELETE FROM ip_banned","DELETE FROM account","INSERT IGNORE INTO realmlist(id) VALUES(1)"
        ];foreach(var sql in statements){await using var command=new MySqlCommand(sql,c);await command.ExecuteNonQueryAsync(Token);}
        var native=new NativeOptions{ConnectionString=connection,AuthDatabase="realmportal_tests",AuthDomainId="test",StatePath=Path.Combine(Path.GetTempPath(),"realmportal-native-security-"+Guid.NewGuid().ToString("N")+".json"),Realms=[new(){Id=1,Host="localhost",Port=8085,CharacterDatabase="characters",WorldDatabase="world"}]};return(new(()=>native,()=>["SOAP"]),native,connection);
    }
    [Fact]public async Task NativeFirstAdminNeedsVerifiedFactorAndBootstrapConnection()
    {var s=await Setup();var salt=System.Security.Cryptography.RandomNumberGenerator.GetBytes(32);var verifier=WotlkCredentials.Verifier("FIRSTGM",SecurityTestContext.Password,salt);await Assert.ThrowsAsync<DemoException>(()=>s.Accounts.CreateAsync("FIRSTGM",salt,verifier,"",new byte[20],true,token:Token));Assert.False(await s.Accounts.HasHumanAdminAsync(Token));var a=await s.Accounts.CreateAsync("FIRSTGM",salt,verifier,"",new byte[20],true,s.Connection,Token);Assert.True(a.GlobalAdmin);Assert.True(await s.Accounts.HasHumanAdminAsync(Token));await Assert.ThrowsAsync<DemoException>(()=>s.Accounts.CreateAsync("SECONDGM",salt,verifier,"",new byte[20],true,s.Connection,Token));await using var c=new MySqlConnection(s.Connection);await c.OpenAsync(Token);await using var q=new MySqlCommand("SELECT gmlevel FROM account_access WHERE id=@id AND RealmID=-1",c);q.Parameters.AddWithValue("@id",a.Id);Assert.Equal(3,Convert.ToInt32(await q.ExecuteScalarAsync(Token)));}
    [Fact]public async Task NativeFactorWritesUseCompareAndSwapAndKeepRegistrationEmail()
    {var s=await Setup();var salt=System.Security.Cryptography.RandomNumberGenerator.GetBytes(32);var a=await s.Accounts.CreateAsync("ALICE",salt,WotlkCredentials.Verifier("ALICE",SecurityTestContext.Password,salt),"original@example.test",null,false,token:Token);Assert.True(await s.Accounts.ReplaceFactorAsync(a,new byte[20],Token));Assert.False(await s.Accounts.ReplaceFactorAsync(a,null,Token));var next=(await s.Accounts.FindIdAsync(a.Id.ToString(),Token))!;Assert.True(await s.Accounts.ChangeEmailAsync(next,"new@example.test",Token));await using var c=new MySqlConnection(s.Connection);await c.OpenAsync(Token);await using var q=new MySqlCommand("SELECT reg_mail FROM account WHERE id=@id",c);q.Parameters.AddWithValue("@id",a.Id);Assert.Equal("original@example.test",await q.ExecuteScalarAsync(Token));}
    [Fact]public async Task NativeLoginEnforcesMandatoryEnrollmentAndRevokesSessionsOnFactorChange()
    {var s=await Setup();var salt=System.Security.Cryptography.RandomNumberGenerator.GetBytes(32);var a=await s.Accounts.CreateAsync("ALICE",salt,WotlkCredentials.Verifier("ALICE",SecurityTestContext.Password,salt),"",null,false,token:Token);var state=new MemorySecurityStore();await state.UpdateAsync(d=>{d.Mail=d.Mail with{Policy=new(PlayerTotpRequired:true)};return true;},Token);var clock=new SecurityClock();var security=new AccountSecurityService(state,s.Accounts,clock,"Family",new RecordingMailTransport());var backend=new NativeBackend(s.Native,clock,security:security);var login=await backend.AuthenticateAsync(new("ALICE","","player",SecurityTestContext.Password,"127.0.0.1"),Token);Assert.True(login.Account.SecurityOnly);var actor=await backend.ResolveSessionAsync(login.SessionToken,Token);Assert.True(actor.SecurityOnly);await s.Accounts.ReplaceFactorAsync(a,new byte[20],Token);await Assert.ThrowsAsync<DemoException>(()=>backend.ResolveSessionAsync(login.SessionToken,Token));}
}
