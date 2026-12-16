using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RealmPortal.Contracts;
using RealmPortal.Native.Payments;
using RealmPortal.Native.Persistence;
using Xunit;

namespace RealmPortal.Native.Tests;

[Collection("PortalMySql")]
public sealed class PlayerServiceTests
{
    private static CancellationToken Token=>TestContext.Current.CancellationToken;
    private static readonly PortalActor Alice=new("service-tests","71","ALICE",false);
    private static readonly PortalActor Bob=new("service-tests","72","BOB",false);
    private sealed class Gateway:IPlayerServiceGateway
    {
        public int Dispatches,Inspections,Revision=1,SettingsRevision;
        public string Context="frozen-plan",Price="7";
        public bool Reject,Unknown;
        public ServiceOutcome Outcome=new("queued","Waiting for world entry.","native-operation-one");
        public Task<ServicePreview> PreviewAsync(PortalActor actor,QuoteRequest request,CancellationToken token)
        {
            if(Reject)throw new DemoException("Character became online.",409);
            return Task.FromResult(new ServicePreview(new("",request.Kind,request.Kind=="store"?"Torch of Holy Fire":request.Kind=="store-set"?"Raid starter set":PlayerServices.Name(request.Kind),request.RealmId,request.CharacterId,"Testpal",Revision,Price,default,[],request),Context,SettingsRevision,"character:"+request.RealmId+":"+request.CharacterId));
        }
        public Task<ServiceOutcome> DispatchAsync(PortalActor actor,PortalServiceOrderRow order,QuoteInfo quote,string context,CancellationToken token)
        {Interlocked.Increment(ref Dispatches);if(Unknown)throw new HttpRequestException("Lost native acknowledgement.");return Task.FromResult(Outcome);}
        public Task<ServiceOutcome> InspectAsync(PortalActor actor,PortalServiceOrderRow order,QuoteInfo quote,string context,bool cancel,CancellationToken token)
        {Interlocked.Increment(ref Inspections);return Task.FromResult(cancel?new ServiceOutcome("cancelled","Native cancellation acknowledged.","native-operation-one"):Outcome);}
    }
    private sealed record Fixture(PortalDataOptions Options,MySqlServiceOrders Repository,Gateway Gateway,PlayerServices Service,SecurityClock Clock)
    {
        public Task<QuoteInfo> Quote(string id="1")=>Service.QuoteAsync(Alice,new("ff","1",id,FastForward:new("apply","paladin",80,"normal","Protection")),Token);
        public Task<(WalletInfo Wallet,LedgerLine[] Ledger,PortalPaymentRow[] Orders)> Wallet()=>new MySqlPaymentRepository(Options).WalletAsync(MySqlServiceOrders.ActorKey(Alice),Token);
    }
    private static PortalDbContext Db(PortalDataOptions o)=>new(new DbContextOptionsBuilder<PortalDbContext>().UseMySql(o.ConnectionString,new MySqlServerVersion(new Version(8,4,0))).Options);
    private static async Task<Fixture> Setup(string balance="20")
    {
        var o=SecurityPersistenceTests.Options();var native=new NativeOptions{SecretsKey=new string('a',64),Realms=[new(){Id=1,Host="world",CharacterDatabase="characters",WorldDatabase="world"}]};
        var store=new MySqlPortalDocumentStore(native,o);await store.InitializeAsync(Token);
        await using var db=Db(o);await db.ServiceOrders.ExecuteDeleteAsync(Token);await db.ServiceQuotes.ExecuteDeleteAsync(Token);
        await db.Receipts.Where(x=>x.ActorId=="71"||x.ActorId=="72").ExecuteDeleteAsync(Token);await db.Ledger.Where(x=>x.ActorKey=="service-tests:71").ExecuteDeleteAsync(Token);await db.Wallets.Where(x=>x.Id=="service-tests:71").ExecuteDeleteAsync(Token);
        db.Wallets.Add(new(){Id="service-tests:71",Total=balance});await db.SaveChangesAsync(Token);
        var gateway=new Gateway{SettingsRevision=(await store.ReadAsync(true,Token)).Settings.Revision};var repo=new MySqlServiceOrders(o);var clock=new SecurityClock();return new(o,repo,gateway,new(repo,gateway,clock),clock);
    }
    private static CommandRequest Confirm(QuoteInfo q,string id="request-one")=>new(id,DemoOperation.ConfirmQuote,QuoteId:q.Id);

    [Theory][InlineData("rename")][InlineData("customize")][InlineData("race")][InlineData("faction")][InlineData("ff")]
    public void PlayerServicePolicyRequiresExactOwnedOfflineHumanWithoutPendingChanges(string kind)
    {
        var q=new QuoteRequest(kind,"1","12");var c=new CharacterInfo("12","71","1","Testpal","paladin",80,"Protection",false,null,"Stormwind","","0",[]);
        PlayerServicePolicy.ValidateCharacter(Alice,q,c);
        foreach(var wrong in new[]{c with{AccountId="72"},c with{RealmId="2"},c with{Id="13"}})Assert.Equal(404,Assert.Throws<DemoException>(()=>PlayerServicePolicy.ValidateCharacter(Alice,q,wrong)).StatusCode);
        Assert.Equal(403,Assert.Throws<DemoException>(()=>PlayerServicePolicy.ValidateCharacter(Alice,q,c with{IsBot=true})).StatusCode);
        Assert.Equal(409,Assert.Throws<DemoException>(()=>PlayerServicePolicy.ValidateCharacter(Alice,q,c with{Online=true})).StatusCode);
        foreach(var flag in new[]{1,8,64,128})Assert.Equal(409,Assert.Throws<DemoException>(()=>PlayerServicePolicy.ValidateCharacter(Alice,q,c with{PendingServiceFlags=flag})).StatusCode);
    }
    [Fact]public async Task ServiceQuoteLimitIsPersistentAndExpiryAllowsANewQuote()
    {
        var s=await Setup();for(var i=0;i<100;i++)await s.Quote();
        var reopened=new PlayerServices(new(s.Options),s.Gateway,s.Clock);Assert.Equal(429,(await Assert.ThrowsAsync<DemoException>(()=>reopened.QuoteAsync(Alice,new("rename","1","1"),Token))).StatusCode);
        s.Clock.Current=s.Clock.Current.AddMinutes(5);await reopened.QuoteAsync(Alice,new("rename","1","1"),Token);Assert.Equal(0,s.Gateway.Dispatches);
    }

    [Fact]public async Task PaidServiceHoldsThenDebitsExactlyOnceAcrossRetriesAndReopenedRepository()
    {
        var s=await Setup();var q=await s.Quote();var request=Confirm(q);
        await Task.WhenAll(Enumerable.Range(0,8).Select(_=>s.Service.ExecuteAsync(Alice,request,Token)));
        Assert.Equal(1,s.Gateway.Dispatches);Assert.Equal(new WalletInfo("20","7","13"),(await s.Wallet()).Wallet);Assert.Empty((await s.Wallet()).Ledger);
        var reopened=new PlayerServices(new(s.Options),s.Gateway,s.Clock);var order=Assert.Single(await reopened.ListAsync(Alice,null,Token));Assert.Equal("queued",order.Status);
        s.Gateway.Outcome=new("completed","Native atomic completion.","native-operation-one");
        await Task.WhenAll(Enumerable.Range(0,8).Select(i=>reopened.ExecuteAsync(Alice,new("refresh-request-"+i,DemoOperation.RefreshServiceOrder,Value:order.Id),Token)));
        Assert.Equal(1,s.Gateway.Dispatches);var wallet=await s.Wallet();Assert.Equal(new WalletInfo("13","0","13"),wallet.Wallet);Assert.Equal("-7",Assert.Single(wallet.Ledger).Amount);Assert.Equal(order.Id,wallet.Ledger[0].Reference);
        Assert.Equal("completed",Assert.Single(await reopened.ListAsync(Alice,null,Token)).Status);
        await using var db=Db(s.Options);var receipt=await db.Receipts.SingleAsync(x=>x.ActorId=="71"&&x.RequestId==request.RequestId,Token);Assert.Equal("completed",receipt.Status);Assert.Null(receipt.NativeJobId);Assert.True(await db.Audit.AnyAsync(x=>x.Action=="PlayerService:ff"&&x.Result.Contains(order.Id),Token));
    }
    [Fact]public async Task ServiceRequestsBindOwnerQuoteAndPayloadAndRejectReuse()
    {
        var s=await Setup();var q=await s.Quote();var request=Confirm(q);await s.Service.ExecuteAsync(Alice,request,Token);var order=Assert.Single(await s.Service.ListAsync(Alice,null,Token));
        Assert.Equal(409,(await Assert.ThrowsAsync<DemoException>(()=>s.Service.ExecuteAsync(Alice,request with{Amount="999"},Token))).StatusCode);
        Assert.Equal(409,(await Assert.ThrowsAsync<DemoException>(()=>s.Service.ExecuteAsync(Alice,request with{RequestId="request-two"},Token))).StatusCode);
        Assert.Equal(404,(await Assert.ThrowsAsync<DemoException>(()=>s.Service.ExecuteAsync(Bob,Confirm(q),Token))).StatusCode);
        Assert.Equal(404,(await Assert.ThrowsAsync<DemoException>(()=>s.Service.ExecuteAsync(Bob,new("refresh-other",DemoOperation.RefreshServiceOrder,Value:order.Id),Token))).StatusCode);
        Assert.Empty(await s.Service.ListAsync(Bob,null,Token));Assert.Empty(await s.Service.ListAsync(Alice with{AuthDomainId="other"},null,Token));Assert.Empty(await s.Service.ListAsync(Alice,["2"],Token));Assert.Single(await s.Service.ListAsync(Alice,["1"],Token));Assert.Equal(1,s.Gateway.Dispatches);
    }
    [Theory][InlineData("expired")][InlineData("revision")][InlineData("profile")][InlineData("price")][InlineData("online")][InlineData("settings")]
    public async Task ChangedOrExpiredServiceQuoteCannotReserveOrDispatch(string change)
    {
        var s=await Setup();var q=await s.Quote();
        switch(change){case "expired":s.Clock.Current=q.ExpiresAt;break;case "revision":s.Gateway.Revision++;break;case "profile":s.Gateway.Context="changed-plan";break;case "price":s.Gateway.Price="8";break;case "online":s.Gateway.Reject=true;break;case "settings":await using(var db=Db(s.Options)){await db.Configurations.ExecuteUpdateAsync(b=>b.SetProperty(x=>x.Revision,x=>x.Revision+1),Token);}break;}
        Assert.Equal(409,(await Assert.ThrowsAsync<DemoException>(()=>s.Service.ExecuteAsync(Alice,Confirm(q),Token))).StatusCode);
        Assert.Equal(0,s.Gateway.Dispatches);Assert.Empty(await s.Service.ListAsync(Alice,null,Token));Assert.Equal(new WalletInfo("20","0","20"),(await s.Wallet()).Wallet);
    }
    [Fact]public async Task ConcurrentServiceOrdersCannotOverspendOrOverlapOneCharacter()
    {
        var s=await Setup("10");var one=await s.Quote("1");var two=await s.Quote("2");
        async Task<bool> Try(QuoteInfo q,string id){try{await s.Service.ExecuteAsync(Alice,Confirm(q,id),Token);return true;}catch(DemoException e){Assert.Equal(409,e.StatusCode);return false;}}
        var results=await Task.WhenAll(Try(one,"parallel-one"),Try(two,"parallel-two"));Assert.Single(results,x=>x);Assert.Equal(1,s.Gateway.Dispatches);Assert.Equal(new WalletInfo("10","7","3"),(await s.Wallet()).Wallet);
        s=await Setup("20");one=await s.Quote();two=await s.Quote();results=await Task.WhenAll(Try(one,"same-target-one"),Try(two,"same-target-two"));Assert.Single(results,x=>x);Assert.Single(await s.Service.ListAsync(Alice,null,Token));Assert.Equal(1,s.Gateway.Dispatches);
    }
    [Fact]public async Task UnknownServiceResponseKeepsHoldAndNeverBlindlyRedispatches()
    {
        var s=await Setup();s.Gateway.Unknown=true;var q=await s.Quote();var request=Confirm(q);await s.Service.ExecuteAsync(Alice,request,Token);
        var order=Assert.Single(await s.Service.ListAsync(Alice,null,Token));Assert.Equal("unknown",order.Status);s.Clock.Current=s.Clock.Current.AddDays(2);await s.Service.ExecuteAsync(Alice,request,Token);Assert.Equal(1,s.Gateway.Dispatches);Assert.Equal(new WalletInfo("20","7","13"),(await s.Wallet()).Wallet);
        s.Gateway.Outcome=new("completed","Recovered native receipt.");await s.Service.ExecuteAsync(Alice,new("refresh-unknown",DemoOperation.RefreshServiceOrder,Value:order.Id),Token);Assert.Equal(1,s.Gateway.Inspections);Assert.Equal("-7",Assert.Single((await s.Wallet()).Ledger).Amount);
    }
    [Fact]public async Task NativeReservedFastForwardMustBeCancelledNativelyBeforeReleasingItsHold()
    {
        var s=await Setup();s.Gateway.Outcome=new("reserved","Waiting for first login.","native-reservation");await s.Service.ExecuteAsync(Alice,Confirm(await s.Quote()),Token);
        var order=Assert.Single(await s.Service.ListAsync(Alice,null,Token));Assert.Equal("reserved",order.Status);await s.Service.ExecuteAsync(Alice,new("cancel-reservation",DemoOperation.CancelServiceOrder,Value:order.Id),Token);
        Assert.Equal(1,s.Gateway.Inspections);Assert.Equal("cancelled",Assert.Single(await s.Service.ListAsync(Alice,null,Token)).Status);Assert.Equal(new WalletInfo("20","0","20"),(await s.Wallet()).Wallet);Assert.Empty((await s.Wallet()).Ledger);
    }
    [Fact]public async Task LocalCancellationAndDispatchTransitionAreMutuallyExclusive()
    {
        var s=await Setup();var q=await s.Quote();var stored=await s.Repository.GetQuoteAsync(Alice,q.Id,Token);var reserved=await s.Repository.ReserveAsync(Alice,Confirm(q),stored,"character:1:1",s.Clock.Current.UtcTicks,Token);
        await s.Service.ExecuteAsync(Alice,new("cancel-before-dispatch",DemoOperation.CancelServiceOrder,Value:reserved.Order.Id),Token);
        Assert.False(await s.Repository.BeginDispatchAsync(reserved.Order.Id,s.Clock.Current.UtcTicks,Token));Assert.Equal(0,s.Gateway.Dispatches);Assert.Equal(new WalletInfo("20","0","20"),(await s.Wallet()).Wallet);
    }
    [Fact]public async Task ManualServiceSettlementRequiresCurrentRealmAdminAndIsAuditedOnce()
    {
        var s=await Setup();s.Gateway.Unknown=true;await s.Service.ExecuteAsync(Alice,Confirm(await s.Quote()),Token);var order=Assert.Single(await s.Service.ListAsync(Alice,null,Token));var request=new CommandRequest("manual-request",DemoOperation.SettleServiceOrder,Value:order.Id,Amount:"completed",Reason:"Verified in game");
        await Assert.ThrowsAsync<DemoException>(()=>s.Service.SettleAsync(Alice,request,["1"],Token));var gm=new PortalActor("service-tests","99","REALMGM",true);
        await Assert.ThrowsAsync<DemoException>(()=>s.Service.SettleAsync(gm,request,["2"],Token));Assert.Empty((await s.Wallet()).Ledger);
        await Assert.ThrowsAsync<DemoException>(()=>s.Service.SettleAsync(gm,request,["1"],Token));s.Clock.Current=s.Clock.Current.AddMinutes(3);
        await s.Service.SettleAsync(gm,request,["1"],Token);await s.Service.SettleAsync(gm,request,["1"],Token);Assert.Single((await s.Wallet()).Ledger);
        await using var db=Db(s.Options);var audit=Assert.Single(await db.Audit.Where(x=>x.Actor=="REALMGM"&&x.Result.Contains(order.Id)).ToArrayAsync(Token));Assert.Equal("Verified in game",audit.Reason);Assert.Equal(1,s.Gateway.Dispatches);
    }
    [Fact]public async Task PaymentCreditAndServiceCompletionShareOneAtomicWalletWithoutLostUpdates()
    {
        var s=await Setup();await s.Service.ExecuteAsync(Alice,Confirm(await s.Quote()),Token);var order=Assert.Single(await s.Service.ListAsync(Alice,null,Token));s.Gateway.Outcome=new("completed","Done.");
        var payment=new PortalPaymentRow{Id=Guid.NewGuid().ToString("N"),ActorKey="service-tests:71",RequestId=Guid.NewGuid().ToString("N"),RequestHash=new string('a',64),Shards="11",ProviderId="dummy",Environment="sandbox",Currency="EUR"};var repo=new MySqlPaymentRepository(s.Options);await repo.ReserveAsync(payment,Token);await repo.BindAsync(payment.Id,new("external-"+payment.Id,null),1,Token);
        await Task.WhenAll(s.Service.ExecuteAsync(Alice,new("refresh-with-credit",DemoOperation.RefreshServiceOrder,Value:order.Id),Token),repo.ApplyAsync(payment.Id,new("external-"+payment.Id,"transaction-"+payment.Id,0,"EUR"),"evt-"+payment.Id,"hash",2,Token));
        var result=await s.Wallet();Assert.Equal(new WalletInfo("24","0","24"),result.Wallet);Assert.Equal(2,result.Ledger.Length);Assert.Equal(new[]{"-7","11"},result.Ledger.Select(x=>x.Amount).Order().ToArray());
    }
    [Theory][InlineData("wrong-request")][InlineData("wrong-target")][InlineData("wrong-gear")][InlineData("missing-job")]
    public void FastForwardAcknowledgementMustMatchTheFrozenOrder(string change)
    {
        var q=new QuoteInfo("q","ff","FF","1","12","Testpal",1,"7",default,[],new("ff","1","12",FastForward:new("apply","paladin",80,"normal","Protection")));
        var o=new PortalServiceOrderRow{ActorId="71",NativeRequestId="rp-request-one"};
        using var valid=JsonDocument.Parse("""{"accountId":71,"requestId":"rp-request-one","jobId":3,"characterGuid":12,"level":80,"gear":"normal","status":"completed"}""");Assert.Equal("completed",PlayerServiceReplies.FastForward(valid.RootElement,o,q).Status);
        var data=JsonSerializer.Deserialize<Dictionary<string,JsonElement>>(valid.RootElement.GetRawText())!;
        data[change switch{"wrong-request"=>"requestId","wrong-target"=>"characterGuid","wrong-gear"=>"gear",_=>"jobId"}]=JsonSerializer.SerializeToElement(change switch{"wrong-request"=>"other","wrong-target"=>"99","wrong-gear"=>"heroic",_=>"0"});
        using var bad=JsonDocument.Parse(JsonSerializer.Serialize(data));Assert.Equal("unknown",PlayerServiceReplies.FastForward(bad.RootElement,o,q).Status);
    }
    [Theory][InlineData(false,false,"failed")][InlineData(true,true,"completed")][InlineData(true,false,"unknown")]
    public void AccessReceiptCannotChargeAnUnchangedOrUnusableGrant(bool changed,bool access,string expected)
    {
        var o=new PortalServiceOrderRow{ActorId="71",RealmId="1",NativeRequestId="rp-access-one"};
        using var json=JsonDocument.Parse(JsonSerializer.Serialize(new{realmId="1",data=new{accountId="71",requestId="rp-access-one",action="grant",operationId="operation-one",status="completed",result=new{accountId="71",changed,ownAccess=access}}}));
        Assert.Equal(expected,PlayerServiceReplies.Access(json.RootElement,o).Status);
        Assert.Equal("unknown",PlayerServiceReplies.Access(json.RootElement,withActor()).Status);
        PortalServiceOrderRow withActor()=>new(){ActorId="72",RealmId=o.RealmId,NativeRequestId=o.NativeRequestId};
    }
    [Theory][InlineData("store")][InlineData("store-set")]public async Task StoreConfirmationPreservesItemNameAndNeverRedispatchesAnUncertainParcel(string kind)
    {
        var s=await Setup();s.Gateway.Unknown=true;
        var q=await s.Service.QuoteAsync(Alice,new(kind,"1","12",ProductId:kind=="store"?"40395":new string('a',32)),Token);
        var request=Confirm(q,"store-request");await Task.WhenAll(Enumerable.Range(0,6).Select(_=>s.Service.ExecuteAsync(Alice,request,Token)));
        var reopened=new PlayerServices(new(s.Options),s.Gateway,s.Clock);var order=Assert.Single(await reopened.ListAsync(Alice,null,Token));
        Assert.Equal(q.Name,order.Name);Assert.Equal("unknown",order.Status);Assert.Equal(1,s.Gateway.Dispatches);Assert.Equal(new WalletInfo("20","7","13"),(await s.Wallet()).Wallet);Assert.Empty((await s.Wallet()).Ledger);
        s.Gateway.Outcome=new("completed","Exact persisted parcel found.","mail:731");
        await reopened.ExecuteAsync(Alice,new("store-inspect",DemoOperation.RefreshServiceOrder,Value:order.Id),Token);
        Assert.Equal(1,s.Gateway.Dispatches);Assert.Equal("-7",Assert.Single((await s.Wallet()).Ledger).Amount);
    }

}
