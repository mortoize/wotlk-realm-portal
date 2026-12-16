using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RealmPortal.Contracts;
using RealmPortal.Native.Payments;
using RealmPortal.Native.Persistence;
using RealmPortal.Native.Professions;
using Xunit;
namespace RealmPortal.Native.Tests;

[Collection("PortalMySql")]
public sealed class ProfessionPersistenceTests
{
    private static CancellationToken Token=>TestContext.Current.CancellationToken;
    private static readonly PortalActor Actor=new("profession-tests","71","ALICE",false);
    private sealed class Gateway:IPlayerServiceGateway
    {
        public string State="queued";
        public bool LostAck,ForeignReceipt;
        public int Dispatches,Reads;
        public TaskCompletionSource? ReadStarted,ReadRelease;
        public int Revision;
        private readonly ProfessionContext context=ProfessionContractTests.Context() with{Plan=ProfessionContractTests.Plan() with{AccountId=71}};
        public Task<ServicePreview> PreviewAsync(PortalActor actor,QuoteRequest request,CancellationToken token)=>Task.FromResult(new ServicePreview(
            new("",request.Kind,"Profession boost","1","200","Testengineer",1,"7",default,[],request),JsonSerializer.Serialize(context,ProfessionContract.Json),Revision,"character:1:200"));
        private ServiceOutcome Reply(PortalServiceOrderRow order)
        {
            var root=ProfessionContractTests.Receipt(State,State is "completed" or "no_changes",State is "failed" or "cancelled");
            root["accountId"]=ForeignReceipt?72:71;root["requestId"]=order.NativeRequestId;
            return ProfessionContract.Receipt(JsonSerializer.SerializeToElement(root),order,context);
        }
        public Task<ServiceOutcome> DispatchAsync(PortalActor actor,PortalServiceOrderRow order,QuoteInfo quote,string frozen,CancellationToken token)
        {Dispatches++;if(LostAck)throw new HttpRequestException("Native reply lost.");return Task.FromResult(Reply(order));}
        public Task<ServiceOutcome> InspectAsync(PortalActor actor,PortalServiceOrderRow order,QuoteInfo quote,string frozen,bool cancel,CancellationToken token)=>Task.FromResult(Reply(order));
        public async Task<ServiceOutcome?> ReconcileAsync(PortalServiceOrderRow order,QuoteInfo quote,string frozen,CancellationToken token)
        {
            Interlocked.Increment(ref Reads);ReadStarted?.TrySetResult();
            if(ReadRelease is not null)await ReadRelease.Task.WaitAsync(token);
            return Reply(order);
        }
    }
    private sealed record Fixture(PortalDataOptions Options,MySqlServiceOrders Repository,Gateway Gateway,PlayerServices Service,SecurityClock Clock)
    {
        public Task<QuoteInfo> Quote()=>Service.QuoteAsync(Actor,new("profession","1","200",Profession:new("engineering")),Token);
        public Task<(WalletInfo Wallet,LedgerLine[] Ledger,PortalPaymentRow[] Orders)> Wallet()=>new MySqlPaymentRepository(Options).WalletAsync(MySqlServiceOrders.ActorKey(Actor),Token);
    }
    private static PortalDbContext Db(PortalDataOptions o)=>new(new DbContextOptionsBuilder<PortalDbContext>().UseMySql(o.ConnectionString,new MySqlServerVersion(new Version(8,4,0))).Options);
    private static async Task<Fixture> Setup()
    {
        var o=SecurityPersistenceTests.Options();var native=new NativeOptions{SecretsKey=new string('a',64),Realms=[new(){Id=1,Host="world",CharacterDatabase="characters",WorldDatabase="world"}]};
        var store=new MySqlPortalDocumentStore(native,o);await store.InitializeAsync(Token);
        await using var db=Db(o);await db.ServiceOrders.ExecuteDeleteAsync(Token);await db.ServiceQuotes.ExecuteDeleteAsync(Token);
        await db.Receipts.Where(x=>x.ActorId=="71").ExecuteDeleteAsync(Token);await db.Ledger.Where(x=>x.ActorKey=="profession-tests:71").ExecuteDeleteAsync(Token);
        await db.Wallets.Where(x=>x.Id=="profession-tests:71").ExecuteDeleteAsync(Token);db.Wallets.Add(new(){Id="profession-tests:71",Total="20"});await db.SaveChangesAsync(Token);
        var repository=new MySqlServiceOrders(o);var gateway=new Gateway{Revision=(await store.ReadAsync(true,Token)).Settings.Revision};var clock=new SecurityClock();
        return new(o,repository,gateway,new(repository,gateway,clock),clock);
    }
    private static async Task<OrderInfo> Submit(Fixture fixture)
    {
        var quote=await fixture.Quote();await fixture.Service.ExecuteAsync(Actor,new("profession-request",DemoOperation.ConfirmQuote,QuoteId:quote.Id),Token);
        return Assert.Single(await fixture.Service.ListAsync(Actor,null,Token));
    }
    [Fact]public async Task NoChangesReleasesHoldWithoutDebitAndCannotBeChargedByRepeatedRefresh()
    {
        var s=await Setup();var order=await Submit(s);Assert.Equal("queued",order.Status);Assert.True(order.CanCancel);
        Assert.Equal("7",(await s.Wallet()).Wallet.Held);s.Gateway.State="no_changes";
        await s.Service.ExecuteAsync(Actor,new("refresh-profession",DemoOperation.RefreshServiceOrder,Value:order.Id),Token);
        await s.Service.ExecuteAsync(Actor,new("refresh-again",DemoOperation.RefreshServiceOrder,Value:order.Id),Token);
        var wallet=await s.Wallet();Assert.Equal(new WalletInfo("20","0","20"),wallet.Wallet);Assert.Empty(wallet.Ledger);
        var row=await s.Repository.FindAsync(order.Id,Token);Assert.Equal("no_changes",row.Status);Assert.Null(row.ActiveTargetKey);Assert.Equal(1,s.Gateway.Dispatches);
    }
    [Fact]public async Task LostDispatchAcknowledgementResumesByReadAfterRestartAndDebitsExactlyOnce()
    {
        var s=await Setup();s.Gateway.LostAck=true;var order=await Submit(s);Assert.Equal("unknown",order.Status);
        s.Gateway.State="completed";s.Clock.Current=s.Clock.Current.AddMinutes(1);
        var restarted=new PlayerServices(s.Repository,s.Gateway,s.Clock);await restarted.ReconcileAsync(Token);await s.Service.ReconcileAsync(Token);
        var wallet=await s.Wallet();Assert.Equal(new WalletInfo("13","0","13"),wallet.Wallet);Assert.Equal("-7",Assert.Single(wallet.Ledger).Amount);
        Assert.Equal("completed",(await s.Repository.FindAsync(order.Id,Token)).Status);Assert.Equal(1,s.Gateway.Dispatches);Assert.Equal(1,s.Gateway.Reads);
    }
    [Fact]public async Task ForeignReceiptDuringBackgroundReadRetainsWalletHoldAndActiveTarget()
    {
        var s=await Setup();var order=await Submit(s);s.Gateway.State="completed";s.Gateway.ForeignReceipt=true;s.Clock.Current=s.Clock.Current.AddMinutes(1);
        await s.Service.ReconcileAsync(Token);
        var wallet=await s.Wallet();Assert.Equal(new WalletInfo("20","7","13"),wallet.Wallet);Assert.Empty(wallet.Ledger);
        var row=await s.Repository.FindAsync(order.Id,Token);Assert.Equal("unknown",row.Status);Assert.NotNull(row.ActiveTargetKey);
    }
    [Fact]public async Task TwoReconciliationProcessesShareADatabaseLeaseAndNeverRedispatch()
    {
        var s=await Setup();await Submit(s);s.Clock.Current=s.Clock.Current.AddMinutes(1);
        s.Gateway.ReadStarted=new(TaskCreationOptions.RunContinuationsAsynchronously);s.Gateway.ReadRelease=new(TaskCreationOptions.RunContinuationsAsynchronously);
        var a=s.Service.ReconcileAsync(Token);await s.Gateway.ReadStarted.Task.WaitAsync(TimeSpan.FromSeconds(10),Token);
        var b=new PlayerServices(s.Repository,s.Gateway,s.Clock);await b.ReconcileAsync(Token);
        Assert.Equal(1,s.Gateway.Reads);s.Gateway.ReadRelease.SetResult();await a;Assert.Equal(1,s.Gateway.Dispatches);
        Assert.Equal("7",(await s.Wallet()).Wallet.Held);
    }
    [Fact]public async Task ExpiredWorkerLeaseCanBeClaimedAtBoundaryAndOldOwnerCannotReleaseNewLease()
    {
        var s=await Setup();var order=await Submit(s);var now=s.Clock.Current.UtcTicks;
        var first=await s.Repository.ClaimAsync(order.Id,now,Token);Assert.NotNull(first);
        Assert.Null(await s.Repository.ClaimAsync(order.Id,now+TimeSpan.FromMinutes(2).Ticks-1,Token));
        var next=await s.Repository.ClaimAsync(order.Id,now+TimeSpan.FromMinutes(2).Ticks,Token);Assert.NotNull(next);Assert.NotEqual(first,next);
        await s.Repository.ReleaseAsync(order.Id,first!,Token);
        Assert.Equal(next,(await s.Repository.FindAsync(order.Id,Token)).ReconcileLease);
        await s.Repository.ReleaseAsync(order.Id,next!,Token);Assert.Null((await s.Repository.FindAsync(order.Id,Token)).ReconcileLease);
    }
    [Fact]public async Task LegacyEnabledServicesRequireNewPolicyOptInAndPreserveExistingPricesAcrossRestart()
    {
        var s=await Setup();var native=new NativeOptions{SecretsKey=new string('a',64)};
        var first=new MySqlPortalDocumentStore(native,s.Options);
        await first.UpdateAsync(doc=>doc.Settings=doc.Settings with{Professions=null,Services=new(doc.Settings.Services){["profession"]=true,["recipes"]=true},
            Prices=new(doc.Settings.Prices){["professionBase"]="20",["recipeUnit"]="20"}},Token);
        var reopened=new MySqlPortalDocumentStore(native,s.Options);var legacy=await reopened.ReadAsync(true,Token);
        Assert.True(legacy.Settings.Services["profession"]);Assert.Null(legacy.Settings.Professions);
        var policy=new ProfessionPolicy(true,["engineering"],["trainer","all"],"trainer");
        await reopened.UpdateAsync(doc=>doc.Settings=doc.Settings with{Professions=policy},Token);
        var saved=(await first.ReadAsync(true,Token)).Settings;
        Assert.True(saved.Professions!.Configured);Assert.Equal(new[]{"engineering"},saved.Professions.AllowedProfessions);
        Assert.Equal("trainer",saved.Professions.DefaultRecipeMode);Assert.Equal("20",saved.Prices["professionBase"]);Assert.Equal("20",saved.Prices["recipeUnit"]);
    }
}
