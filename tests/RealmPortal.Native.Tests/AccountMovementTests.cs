using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using RealmPortal.Contracts;
using RealmPortal.Dummy;
using RealmPortal.Native.Movements;
using RealmPortal.Native.Persistence;
using RealmPortal.Native.Security;
using Xunit;

namespace RealmPortal.Native.Tests;

public sealed class AccountMovementTests
{
    private static CancellationToken Token=>TestContext.Current.CancellationToken;
    private static readonly PortalActor Source=new("family-auth","101","TESTACCOUNT",false),Target=new("family-auth","102","FAMILYTEST",false),Gm=new("family-auth","9001","SERVERADMIN",true);
    private sealed class Gateway:IMovementGateway
    {
        public int Executions;public bool Available=true,Synthetic=true;public int Revision=1;
        public Task Authorize(PortalActor actor,CancellationToken token)=>Task.CompletedTask;
        public Task<MovementScope> Preview(MovementRow request,CancellationToken token)=>Task.FromResult(new MovementScope([new("lady","p1","Testpal",80,"Paladin",false,false,1)],"0","24",[],Available,Synthetic,Revision,["The source account is retired after merge."]));
        public Task Execute(MovementRow request,MovementPlan plan,CancellationToken token){Executions++;return Task.CompletedTask;}
    }
    private sealed record Fixture(AccountMovementService Service,MemoryMovementStore Store,MemoryGameSecurityStore Accounts,Gateway Gateway,SecurityClock Clock);
    private static Fixture Setup()
    {
        var accounts=new MemoryGameSecurityStore();accounts.Seed(101,"TESTACCOUNT","DemoPass123!");accounts.Seed(102,"FAMILYTEST","DemoPass123!");accounts.Seed(9001,"SERVERADMIN","DemoPass123!",true);
        var clock=new SecurityClock();var security=new AccountSecurityService(new MemorySecurityStore(),accounts,clock,"Tests",new MailTransport(new HttpClient()));var store=new MemoryMovementStore();var gateway=new Gateway();var key=RandomNumberGenerator.GetBytes(32);
        return new(new(store,gateway,accounts,security,()=>new(key),clock),store,accounts,gateway,clock);
    }
    private static async Task<MovementInfo> Joined(Fixture f,string kind="merge")
    {var created=await f.Service.CreateMovementAsync(Source,new(Guid.NewGuid().ToString("N"),kind,kind=="transfer"?"lady":"",kind=="transfer"?"p1":null),Token);Assert.False(created.SourceApproved);Assert.False(created.TargetApproved);return await f.Service.JoinMovementAsync(Target,new(created.Invitation!),Token);}
    private static Task<MovementInfo> Action(Fixture f,PortalActor actor,MovementInfo row,string action,string password="DemoPass123!",string code="")=>f.Service.ActOnMovementAsync(actor,new(row.Id,row.Revision,action,row.Plan?.Hash??"",password,code),Token);

    [Theory][InlineData("merge")][InlineData("transfer")]
    public async Task BothAccountsIndependentlyApproveTheSamePreviewBeforeAnyExecution(string kind)
    {
        var f=Setup();var joined=await Joined(f,kind);Assert.False(joined.SourceApproved);Assert.False(joined.TargetApproved);
        var plan=await Action(f,Source,joined,"preview");var first=await Action(f,Source,plan,"approve");Assert.True(first.SourceApproved);Assert.False(first.TargetApproved);
        await Assert.ThrowsAsync<DemoException>(()=>Action(f,Source,first,"execute"));Assert.Equal(0,f.Gateway.Executions);
        await Assert.ThrowsAsync<DemoException>(()=>Action(f,Gm,first,"approve"));
        var both=await Action(f,Target,first,"approve");Assert.True(both.SourceApproved);Assert.True(both.TargetApproved);Assert.Equal("approved",both.Status);
        var completed=await Action(f,Target,both,"execute");Assert.Equal("completed",completed.Status);Assert.True(completed.SourceApproved&&completed.TargetApproved);Assert.Equal(1,f.Gateway.Executions);
        await Assert.ThrowsAsync<DemoException>(()=>Action(f,Target,both,"execute"));Assert.Equal(1,f.Gateway.Executions);
    }
    [Fact]public async Task InvitationIsNotConsentAndCannotJoinSelfOrBeReassigned()
    {
        var f=Setup();var invitation=await f.Service.CreateMovementAsync(Source,new("invite-one","merge"),Token);
        var repeated=await f.Service.CreateMovementAsync(Source,new("invite-one","merge"),Token);Assert.Equal(invitation.Id,repeated.Id);Assert.Equal(invitation.Invitation,repeated.Invitation);
        await Assert.ThrowsAsync<DemoException>(()=>f.Service.JoinMovementAsync(Source,new(invitation.Invitation!),Token));
        var joined=await f.Service.JoinMovementAsync(Target,new(invitation.Invitation!),Token);Assert.False(joined.SourceApproved||joined.TargetApproved);Assert.Null(joined.Invitation);
        await Assert.ThrowsAsync<DemoException>(()=>f.Service.JoinMovementAsync(Gm,new(invitation.Invitation!),Token));
        await Assert.ThrowsAsync<DemoException>(()=>f.Service.GetMovementAsync(Gm,joined.Id,Token));
    }
    [Fact]public async Task WrongPasswordCannotApproveAndAChangedPlanInvalidatesBoth()
    {
        var f=Setup();var plan=await Action(f,Source,await Joined(f),"preview");
        await Assert.ThrowsAsync<DemoException>(()=>Action(f,Source,plan,"approve","wrong-password"));
        var one=await Action(f,Source,plan,"approve");f.Gateway.Revision++;
        var stale=await f.Service.GetMovementAsync(Target,one.Id,Token);Assert.False(stale.SourceApproved);Assert.Equal("",stale.Plan!.Hash);
        await Assert.ThrowsAsync<DemoException>(()=>Action(f,Target,one,"approve"));var raw=await f.Store.Find(Source,one.Id,Token);Assert.Equal("",raw.SourceApproval);Assert.Equal("",raw.TargetApproval);Assert.Null(raw.PlanJson);
        Assert.Equal(0,f.Gateway.Executions);
    }
    [Fact]public async Task ExpiryAndCredentialChangesRequireBothNewApprovals()
    {
        var f=Setup();var plan=await Action(f,Source,await Joined(f),"preview");var one=await Action(f,Source,plan,"approve");
        f.Accounts.Seed(101,"TESTACCOUNT","ChangedPass123!");var invalid=await f.Service.GetMovementAsync(Target,one.Id,Token);Assert.False(invalid.SourceApproved);
        await Assert.ThrowsAsync<DemoException>(()=>Action(f,Target,one,"approve"));
        var current=await f.Service.GetMovementAsync(Target,one.Id,Token);var fresh=await Action(f,Target,current,"preview");Assert.False(fresh.SourceApproved||fresh.TargetApproved);
        f.Clock.Current=f.Clock.Current.AddMinutes(16);await Assert.ThrowsAsync<DemoException>(()=>Action(f,Target,fresh,"approve"));
    }
    [Fact]public async Task NativeExecutionGateCannotBeBypassedByBothConsentsOrAGm()
    {
        var f=Setup();f.Gateway.Available=false;f.Gateway.Synthetic=false;
        var plan=await Action(f,Source,await Joined(f),"preview");var first=await Action(f,Source,plan,"approve");var both=await Action(f,Target,first,"approve");
        await Assert.ThrowsAsync<DemoException>(()=>Action(f,Target,both,"execute"));Assert.Equal(0,f.Gateway.Executions);
        await Assert.ThrowsAsync<DemoException>(()=>Action(f,Gm,both,"execute"));
    }
    [Fact]public async Task EnrolledFactorRequiresAFreshTotpAndCannotBeReplayed()
    {
        var f=Setup();var secret=RandomNumberGenerator.GetBytes(20);f.Accounts.Seed(101,"TESTACCOUNT","DemoPass123!",factor:secret);
        var plan=await Action(f,Source,await Joined(f),"preview");await Assert.ThrowsAsync<DemoException>(()=>Action(f,Source,plan,"approve"));
        var code=new OtpNet.Totp(secret).ComputeTotp(f.Clock.Current.UtcDateTime);var one=await Action(f,Source,plan,"approve",code:code);Assert.True(one.SourceApproved);
        await Assert.ThrowsAsync<DemoException>(()=>Action(f,Source,one,"approve",code:code));
    }
    [Fact]public async Task DummyMergeMovesSameCharactersAndBalancedShardsAndRetiresOnlySource()
    {
        var engine=new DummyEngine();var beforeSource=await engine.GetSnapshotAsync(Target,Token);var beforeTarget=await engine.GetSnapshotAsync(Source,Token);
        var scope=await engine.PreviewAccountMovementAsync("102","101","merge","",null,Token);Assert.Empty(scope.Blockers);
        var plan=new MovementPlan("merge","102","FAMILYTEST","101","TESTACCOUNT",scope,"accepted-fixture",DateTimeOffset.UtcNow.AddMinutes(5));
        await engine.ExecuteAccountMovementAsync("merge-fixture",plan,"",null,Token);await engine.ExecuteAccountMovementAsync("merge-fixture",plan,"",null,Token);
        var after=await engine.GetSnapshotAsync(Source,Token);Assert.Contains(after.Characters,c=>c.Id=="f1"&&c.AccountId=="101");Assert.Equal(beforeTarget.Characters.Length+beforeSource.Characters.Length,after.Characters.Length);
        Assert.Equal((System.Numerics.BigInteger.Parse(beforeTarget.Wallet.Total)+System.Numerics.BigInteger.Parse(beforeSource.Wallet.Total)-System.Numerics.BigInteger.Parse(scope.Price)).ToString(),after.Wallet.Total);
        await Assert.ThrowsAsync<DemoException>(()=>engine.GetSnapshotAsync(Target,Token));await Assert.ThrowsAsync<DemoException>(()=>engine.AuthenticateAsync(new("FAMILYTEST","123456","player"),Token));
    }
}

[Collection("PortalMySql")]
public sealed class AccountMovementPersistenceTests
{
    [Fact]public async Task ConsentPersistsEncryptedInvitationAndConcurrentJoiningHasOneReceiver()
    {
        var token=TestContext.Current.CancellationToken;var o=SecurityPersistenceTests.Options();
        await new MySqlPortalDocumentStore(new(){SecretsKey=new string('a',64),Realms=[new(){Id=1,Host="world",CharacterDatabase="characters",WorldDatabase="world"}]},o).InitializeAsync(token);
        await using var db=new PortalDbContext(new DbContextOptionsBuilder<PortalDbContext>().UseMySql(o.ConnectionString,new MySqlServerVersion(new Version(8,4,0))).Options);await db.Database.MigrateAsync(token);
        var source=new PortalActor("movement-test","101","SOURCE",false);var a=new PortalActor("movement-test","102","TARGET",false);var b=new PortalActor("movement-test","103","OTHER",false);var store=new MySqlMovementStore(()=>o);
        var protector=new SecurityProtector(RandomNumberGenerator.GetBytes(32));var invitation=SecurityProtector.RandomToken();var now=DateTimeOffset.UtcNow.UtcTicks;
        var row=new MovementRow{Id=Guid.NewGuid().ToString("N"),Domain=source.AuthDomainId,SourceId=source.AccountId,SourceName=source.Name,Kind="merge",RequestId=Guid.NewGuid().ToString("N"),InvitationHash=SecurityProtector.Hash(invitation),InvitationCipher=protector.Protect(invitation),CreatedTicks=now,UpdatedTicks=now,ExpiresTicks=now+TimeSpan.FromHours(1).Ticks};
        var created=await store.Create(source,row,now,token);Assert.DoesNotContain(invitation,created.InvitationCipher);Assert.Equal(invitation,protector.Unprotect(created.InvitationCipher));
        async Task<MovementRow?> Join(PortalActor actor){try{return await new MySqlMovementStore(()=>o).Join(actor,row.InvitationHash,now,token);}catch(DemoException){return null;}}
        var outcomes=await Task.WhenAll(Join(a),Join(b));var winner=Assert.Single(outcomes,x=>x is not null)!;
        var saved=await store.Change(source,row.Id,winner.Revision,"approve",r=>{r.PlanHash=new string('a',64);r.SourceApproval=r.PlanHash;},now,token);
        var reopened=await new MySqlMovementStore(()=>o).Find(source,row.Id,token);Assert.Equal(saved.SourceApproval,reopened.SourceApproval);Assert.Equal("",reopened.TargetApproval);
        var receipt=Assert.Single(await db.Receipts.AsNoTracking().Where(x=>x.Action=="Account:merge:approve"&&x.ContextJson!.Contains(row.Id)).ToArrayAsync(token));Assert.Equal("101",receipt.ActorId);Assert.Equal("global",receipt.RealmId);
        var journal=(IOperationLogStore)new MySqlPortalDocumentStore(new(){SecretsKey=new string('a',64),Realms=[new(){Id=1,Host="world",CharacterDatabase="characters",WorldDatabase="world"}]},o);
        var query=new OperationLogQuery(Realm:"global",Search:"Account:merge:approve",Actor:"101");var selection=new OperationLogSelection(ActorIds:["101"]);
        Assert.Contains((await journal.QueryLogAsync(query,["1"],true,token,selection)).Rows,x=>x.Id==receipt.Id);
        Assert.DoesNotContain((await journal.QueryLogAsync(query,["1"],false,token,selection)).Rows,x=>x.Id==receipt.Id);
        await db.AccountMovements.Where(x=>x.Id==row.Id).ExecuteDeleteAsync(token);
    }
}
