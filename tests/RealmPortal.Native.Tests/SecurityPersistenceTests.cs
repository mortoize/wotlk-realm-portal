using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using RealmPortal.Native.Persistence;
using RealmPortal.Native.Security;
using Xunit;
namespace RealmPortal.Native.Tests;

[Collection("PortalMySql")]
public sealed class SecurityPersistenceTests
{
    private static CancellationToken Token=>TestContext.Current.CancellationToken;
    internal static PortalDataOptions Options()
    {var value=Environment.GetEnvironmentVariable("PORTAL_TEST_MYSQL");Assert.SkipWhen(string.IsNullOrEmpty(value),"Set local PORTAL_TEST_MYSQL.");var cs=new MySqlConnectionStringBuilder(value);Assert.Equal("realmportal_tests",cs.Database);Assert.Contains(cs.Server,new[]{"127.0.0.1","localhost"});Assert.Equal(17831u,cs.Port);return new(){ConnectionString=value!,ApplyMigrations=true};}
    private static PortalDbContext Context(PortalDataOptions o)=>new(new DbContextOptionsBuilder<PortalDbContext>().UseMySql(o.ConnectionString,new MySqlServerVersion(new Version(8,4,0))).Options);
    private static async Task Reset(PortalDataOptions o){await using var db=Context(o);await db.Database.MigrateAsync(Token);await db.SecurityDocuments.ExecuteDeleteAsync(Token);}
    [Fact]public async Task SecurityEfPersistsOnlyEncryptedSecretsAndResumesAcrossInstances()
    {var o=Options();await Reset(o);var key=RandomNumberGenerator.GetBytes(32);var store=new MySqlSecurityStore(()=>o,new(key));await store.UpdateAsync(d=>{d.MailSecret="private-mail-password";d.RefreshToken="private-refresh-token";d.Challenges["pending"]=new(){Id="pending",Payload="private-totp-seed"};return true;},Token);await using var db=Context(o);var raw=Assert.Single(await db.SecurityDocuments.ToArrayAsync(Token));Assert.DoesNotContain("private-",raw.Ciphertext);var reopened=new MySqlSecurityStore(()=>o,new(key));var state=await reopened.ReadAsync(Token);Assert.Equal("private-mail-password",state.MailSecret);Assert.Equal("private-refresh-token",state.RefreshToken);Assert.Equal("private-totp-seed",state.Challenges["pending"].Payload);await Assert.ThrowsAsync<AuthenticationTagMismatchException>(()=>new MySqlSecurityStore(()=>o,new(RandomNumberGenerator.GetBytes(32))).ReadAsync(Token));}
    [Fact]public async Task SecurityEfConcurrentWritersDoNotLoseRecoveryConsumptionOrOutbox()
    {var o=Options();await Reset(o);var protector=new SecurityProtector(RandomNumberGenerator.GetBytes(32));var a=new MySqlSecurityStore(()=>o,protector);var b=new MySqlSecurityStore(()=>o,protector);await a.UpdateAsync(d=>{d.Factors["test:1"]=new(){RecoveryHashes=[SecurityProtector.Hash("one-recovery")]};return true;},Token);var outcomes=await Task.WhenAll(Enumerable.Range(0,8).Select(i=>(i%2==0?a:b).UpdateAsync(d=>{var accepted=d.Factors["test:1"].RecoveryHashes.Remove(SecurityProtector.Hash("one-recovery"));d.Outbox.Add(new(){Id=i.ToString(),Kind="test"});return accepted;},Token)));Assert.Equal(1,outcomes.Count(x=>x));var state=await b.ReadAsync(Token);Assert.Empty(state.Factors["test:1"].RecoveryHashes);Assert.Equal(8,state.Outbox.Select(x=>x.Id).Distinct().Count());Assert.Equal(9,state.Revision);}
}
