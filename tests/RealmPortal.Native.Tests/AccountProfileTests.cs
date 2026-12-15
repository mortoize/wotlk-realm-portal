using Microsoft.EntityFrameworkCore;
using RealmPortal.Contracts;
using RealmPortal.Native.Persistence;
using Xunit;
namespace RealmPortal.Native.Tests;
public sealed class AccountProfileTests
{
    internal static string Avatar(){using var stream=typeof(AccountProfileTests).Assembly.GetManifestResourceStream("RealmPortal.Native.Tests.Fixtures.avatar.txt")!;using var reader=new StreamReader(stream);return reader.ReadToEnd().Trim();}
    [Fact]public void AvatarAcceptsResizedJpegAndRejectsOversizeOrBrokenImageEnvelope()
    {
        var avatar=Avatar();AccountProfileService.ValidateAvatar(avatar);var bytes=Convert.FromBase64String(avatar.Split(',')[1]);
        var sof=Enumerable.Range(0,bytes.Length-8).Single(i=>bytes[i]==255&&bytes[i+1]==0xc0);bytes[sof+7]=1;bytes[sof+8]=1; // width 257
        Assert.Throws<DemoException>(()=>AccountProfileService.ValidateAvatar("data:image/jpeg;base64,"+Convert.ToBase64String(bytes)));
        bytes=Convert.FromBase64String(avatar.Split(',')[1]);bytes[^1]=0;Assert.Throws<DemoException>(()=>AccountProfileService.ValidateAvatar("data:image/jpeg;base64,"+Convert.ToBase64String(bytes)));
    }
    private static CancellationToken Token=>TestContext.Current.CancellationToken;
    [Fact]public async Task ProfileIsOptionalPrivateAndRejectsCrossDomainOrEnrollmentAccess()
    {
        var s=new SecurityTestContext();var service=new AccountProfileService(s.Accounts,new MemoryAccountProfileStore());
        Assert.Equal(new AccountProfile(),await service.GetProfileAsync(s.Alice,Token));
        var saved=await service.SaveProfileAsync(s.Alice,new(" Alice "," Hello ","de"),Token);
        Assert.Equal(new("Alice","Hello","de",Revision:1),saved);
        Assert.Equal(new AccountProfile(),await service.GetProfileAsync(s.Admin,Token));
        Assert.Equal(403,(await Assert.ThrowsAsync<DemoException>(()=>service.GetProfileAsync(s.Alice with{AuthDomainId="another"},Token))).StatusCode);
        Assert.Equal(403,(await Assert.ThrowsAsync<DemoException>(()=>service.SaveProfileAsync(s.Alice with{SecurityOnly=true},saved,Token))).StatusCode);
        Assert.Equal(409,(await Assert.ThrowsAsync<DemoException>(()=>service.SaveProfileAsync(s.Alice,new(),Token))).StatusCode);
        Assert.Equal(saved,await service.GetProfileAsync(s.Alice,Token));
        Assert.Equal("ALICE",(await s.Accounts.FindIdAsync("1",Token))!.Name);
    }
    [Fact]public async Task ProfileRejectsInvalidFieldsAndUnsafeAvatarDataWithoutSaving()
    {
        var s=new SecurityTestContext();var service=new AccountProfileService(s.Accounts,new MemoryAccountProfileStore());
        foreach(var p in new[]{new AccountProfile(DisplayName:new string('a',61)),new(DisplayName:"Bad\nname"),new(Bio:new string('b',501)),new(Language:"invalid"),new(Avatar:"https://external.test/avatar.jpg"),new(Avatar:"data:image/svg+xml;base64,AAAA"),new(Avatar:"data:image/jpeg;base64,AAAA"),new(Avatar:"data:image/jpeg;base64,"+new string('A',180001))})
            Assert.Equal(400,(await Assert.ThrowsAsync<DemoException>(()=>service.SaveProfileAsync(s.Alice,p,Token))).StatusCode);
        Assert.Equal(new AccountProfile(),await service.GetProfileAsync(s.Alice,Token));
        var boundary=await service.SaveProfileAsync(s.Alice,new(new string('a',60),new string('b',500),"ru"),Token);Assert.Equal(1,boundary.Revision);
        var cleared=await service.SaveProfileAsync(s.Alice,new(Revision:boundary.Revision),Token);Assert.Equal("",cleared.DisplayName);Assert.Equal("",cleared.Bio);Assert.Equal("",cleared.Avatar);
    }
    [Theory]
    [InlineData(0)] [InlineData(-1)] [InlineData(1000001)]
    public void DailyRewardAmountRejectsOutOfRangeValues(int amount)=>Assert.Throws<DemoException>(()=>AdminPolicyRules.Validate(new(DailyRewardAmount:amount)));
    [Theory]
    [InlineData(1)] [InlineData(1000000)]
    public void DailyRewardAmountAcceptsInclusiveBounds(int amount)=>AdminPolicyRules.Validate(new(DailyRewardAmount:amount));
}
[Collection("PortalMySql")]
public sealed class AccountProfilePersistenceTests
{
    [Fact]public async Task ProfileEfReopensByAccountRefAndRejectsStaleRevision()
    {
        var token=TestContext.Current.CancellationToken;var o=SecurityPersistenceTests.Options();
        await using var db=new PortalDbContext(new DbContextOptionsBuilder<PortalDbContext>().UseMySql(o.ConnectionString,new MySqlServerVersion(new Version(8,4,0))).Options);
        await db.Database.MigrateAsync(token);await db.Profiles.Where(p=>p.Id=="profile-test:1"||p.Id=="profile-test-other:1").ExecuteDeleteAsync(token);
        var store=new MySqlAccountProfileStore(()=>o);var expected=await store.SaveAsync("profile-test:1",new("Optional Name","A short bio","es",AccountProfileTests.Avatar()),token);
        var reopened=new MySqlAccountProfileStore(()=>o);Assert.Equal(expected,await reopened.GetAsync("profile-test:1",token));
        Assert.Equal(new AccountProfile(),await reopened.GetAsync("profile-test-other:1",token));
        Assert.Equal(409,(await Assert.ThrowsAsync<DemoException>(()=>reopened.SaveAsync("profile-test:1",new("Stale"),token))).StatusCode);
        Assert.Equal(expected,await reopened.GetAsync("profile-test:1",token));
    }
}
