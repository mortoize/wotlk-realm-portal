using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RealmPortal.Contracts;
using RealmPortal.Native.Payments;
using RealmPortal.Native.Persistence;
using RealmPortal.Native.Trade;
using Xunit;
namespace RealmPortal.Native.Tests;

[Collection("PortalMySql")]
public sealed class TradePersistenceTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private static readonly PortalActor Seller = new("trade-test", "51", "SELLER", false), Buyer = new("trade-test", "52", "BUYER", false), Other = new("trade-test", "53", "OTHER", false);
    private sealed class Executor : ITradeAssetExecutor
    {
        public TradeAvailability Availability => TradeRules.DummyAvailable;
        public bool Lost; public int Dispatches, Inspections;
        public string Next = "completed";
        public readonly TradeCandidate Candidate = new(new("instance:123", "71", "item", "Wodin's Lucky Necklace", "1", "version-one", true, "", ItemId: "50452", Quality: 4, Details: ["Enchant: +40 Attack Power", "Socket: Bold Cardinal Ruby", "Durability: 80/100"]), "full-native-state-fixture");
        public Task<TradeCandidate[]> PreviewAsync(PortalActor actor, string realm, string character, CancellationToken token) => Task.FromResult(new[] { Candidate });
        public Task ValidateReceiverAsync(PortalActor actor, string realm, string kind, string? character, CancellationToken token) => character == "72" ? Task.CompletedTask : throw new DemoException("Receiver is not owned/offline.", 409);
        public Task<TradeOutcome> ExecuteAsync(TradeExecution execution, CancellationToken token) { Interlocked.Increment(ref Dispatches); if (Lost) throw new HttpRequestException("Lost reply after dispatch."); return Result(execution); }
        public Task<TradeOutcome> InspectAsync(TradeExecution execution, CancellationToken token) { Interlocked.Increment(ref Inspections); return Result(execution); }
        private Task<TradeOutcome> Result(TradeExecution execution) => Task.FromResult(new TradeOutcome(Next, "Fixture outcome " + Next, Next == "completed" ? "proof:" + execution.OperationId : null));
    }
    private sealed record Fixture(PortalDataOptions Options, MySqlTradeStore Store, Executor Executor, TradeService Service, SecurityClock Clock, int Revision);
    private static PortalDbContext Db(PortalDataOptions o) => new(new DbContextOptionsBuilder<PortalDbContext>().UseMySql(o.ConnectionString, new MySqlServerVersion(new Version(8, 4, 0))).Options);
    private static async Task<Fixture> Setup()
    {
        var options = SecurityPersistenceTests.Options();
        await new MySqlPortalDocumentStore(new() { SecretsKey = new string('a', 64), Realms = [new() { Id = 1, Host = "world", CharacterDatabase = "characters", WorldDatabase = "world" }] }, options).InitializeAsync(Token);
        await using var db = Db(options);
        await db.TradeOperations.ExecuteDeleteAsync(Token); await db.TradeEscrows.ExecuteDeleteAsync(Token); await db.TradeListings.ExecuteDeleteAsync(Token); await db.TradePolicies.ExecuteDeleteAsync(Token);
        await db.ServiceOrders.Where(x => x.Kind == "trade").ExecuteDeleteAsync(Token); await db.Ledger.Where(x => x.ActorKey.StartsWith("trade-test:")).ExecuteDeleteAsync(Token); await db.Wallets.Where(x => x.Id.StartsWith("trade-test:")).ExecuteDeleteAsync(Token);
        var root = await db.Configurations.SingleAsync(x => x.Id == 1, Token); root.TradeFee = "2"; root.ListingHours = 24;
        db.Wallets.AddRange(new PortalWalletRow { Id = "trade-test:51", Total = "3" }, new PortalWalletRow { Id = "trade-test:52", Total = "20" }, new PortalWalletRow { Id = "trade-test:53", Total = "20" });
        await db.SaveChangesAsync(Token); var store = new MySqlTradeStore(options); var executor = new Executor(); var clock = new SecurityClock(); return new(options, store, executor, new(store, executor, clock), clock, root.Revision);
    }
    private static CreateTradeRequest Create(Fixture f, string id = "reserve-one") => new(id, "1", "71", "instance:123", "version-one", "7", f.Revision);
    private static async Task<TradeDetail> Listing(Fixture f) => await f.Service.CreateAsync(Seller, Create(f), Token);
    private static Task<(WalletInfo Wallet, LedgerLine[] Ledger, PortalPaymentRow[] Orders)> Wallet(Fixture f, PortalActor actor) => new MySqlPaymentRepository(f.Options).WalletAsync(MySqlServiceOrders.ActorKey(actor), Token);

    [Fact] public async Task CustodyAndExactSnapshotPersistAcrossInstancesAndDuplicateRequests()
    {
        var f = await Setup(); var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => f.Service.CreateAsync(Seller, Create(f), Token)));
        Assert.Single(results.Select(x => x.Listing.Id).Distinct()); Assert.Equal(1, f.Executor.Dispatches);
        var reopened = new MySqlTradeStore(f.Options); var detail = await reopened.DetailAsync(Seller, results[0].Listing.Id, false, f.Executor.Availability, f.Clock.Current.UtcTicks, Token);
        Assert.Equal("active", detail.Listing.Status); Assert.Contains("Socket: Bold Cardinal Ruby", detail.Details);
        await using var db = Db(f.Options); Assert.Equal("full-native-state-fixture", (await db.TradeEscrows.SingleAsync(Token)).NativePayload);
        await Assert.ThrowsAsync<DemoException>(() => f.Service.CreateAsync(Seller, Create(f) with { Price = "8" }, Token));
        await Assert.ThrowsAsync<DemoException>(() => f.Service.CreateAsync(Seller, Create(f, "duplicate-asset"), Token));
    }
    [Fact] public async Task SaleDebitsBuyerCreditsSellerOnceAndRetainsHistory()
    {
        var f = await Setup(); var listing = await Listing(f); var request = new BuyTradeRequest("buy-one", listing.Listing.Id, listing.Listing.Revision, "72");
        var sold = await f.Service.BuyAsync(Buyer, request, Token); await f.Service.BuyAsync(Buyer, request, Token);
        Assert.Equal("sold", sold.Listing.Status); Assert.Equal("11", (await Wallet(f, Buyer)).Wallet.Total); Assert.Equal("10", (await Wallet(f, Seller)).Wallet.Total);
        Assert.Single((await Wallet(f, Buyer)).Ledger); Assert.Single((await Wallet(f, Seller)).Ledger);
        Assert.Equal(2, f.Executor.Dispatches); await using var db = Db(f.Options); Assert.Single(await db.TradeEscrows.ToArrayAsync(Token)); Assert.Equal(2, await db.TradeOperations.CountAsync(Token));
        Assert.Empty((await f.Store.BrowseAsync(Buyer, new("1"), f.Executor.Availability, f.Clock.Current.UtcTicks, Token)).Rows);
        Assert.Single((await f.Store.BrowseAsync(Buyer, new("1", Scope: "purchases"), f.Executor.Availability, f.Clock.Current.UtcTicks, Token)).Rows);
    }
    [Fact] public async Task ConcurrentBuyersHaveOneWinner()
    {
        var f = await Setup(); var row = (await Listing(f)).Listing;
        async Task<bool> Buy(PortalActor actor) { try { await f.Service.BuyAsync(actor, new("buy-" + actor.AccountId, row.Id, row.Revision, "72"), Token); return true; } catch (DemoException) { return false; } }
        var winners = await Task.WhenAll(Buy(Buyer), Buy(Other)); Assert.Single(winners, x => x); Assert.Equal(2, f.Executor.Dispatches);
        Assert.Equal("10", (await Wallet(f, Seller)).Wallet.Total);
    }
    [Fact] public async Task LostDispatchReplyKeepsHoldAndRecoveryOnlyInspects()
    {
        var f = await Setup(); var row = (await Listing(f)).Listing; f.Executor.Lost = true;
        var unknown = await f.Service.BuyAsync(Buyer, new("buy-lost", row.Id, row.Revision, "72"), Token);
        Assert.Equal("sale-pending", unknown.Listing.Status); Assert.Equal(new WalletInfo("20", "9", "11"), (await Wallet(f, Buyer)).Wallet); Assert.Empty((await Wallet(f, Seller)).Ledger);
        f.Clock.Next(); f.Executor.Lost = false; var reopened = new TradeService(new(f.Options), f.Executor, f.Clock); await reopened.TickAsync("trade-test", Token);
        Assert.Equal(2, f.Executor.Dispatches); Assert.Equal(1, f.Executor.Inspections); Assert.Equal("11", (await Wallet(f, Buyer)).Wallet.Total);
    }
    [Fact] public async Task LeaseLossAfterDurableDispatchCannotRepeatTheEffect()
    {
        var f = await Setup(); var op = await f.Store.CreateAsync(Seller, Create(f), f.Executor.Candidate, f.Clock.Current.UtcTicks, Token);
        var first = await f.Store.ClaimAsync(op.Id, f.Clock.Current.UtcTicks, Token); Assert.True(first!.Value.Dispatch);
        Assert.Null(await f.Store.ClaimAsync(op.Id, f.Clock.Current.UtcTicks, Token));
        f.Clock.Current = f.Clock.Current.AddMinutes(3); await new TradeService(new(f.Options), f.Executor, f.Clock).DriveAsync(op.Id, Token);
        Assert.Equal(0, f.Executor.Dispatches); Assert.Equal(1, f.Executor.Inspections);
        Assert.Equal("active", (await f.Store.DetailAsync(Seller, op.ListingId, false, f.Executor.Availability, f.Clock.Current.UtcTicks, Token)).Listing.Status);
        await f.Store.ApplyAsync(op.Id, first.Value.Lease, new("completed", "Stale lease", "stale-proof"), f.Clock.Current.UtcTicks, Token);
        await using var db = Db(f.Options); Assert.NotEqual("stale-proof", (await db.TradeEscrows.SingleAsync(Token)).CustodyProof);
    }
    [Fact] public async Task RejectedDeliveryReleasesHoldAndAllowsReturnWithoutSellerCredit()
    {
        var f = await Setup(); var row = (await Listing(f)).Listing; f.Executor.Next = "rejected";
        var result = await f.Service.BuyAsync(Buyer, new("reject-buy", row.Id, row.Revision, "72"), Token);
        Assert.Equal("active", result.Listing.Status); Assert.Equal(new WalletInfo("20", "0", "20"), (await Wallet(f, Buyer)).Wallet); Assert.Empty((await Wallet(f, Seller)).Ledger);
        f.Executor.Next = "completed"; var returned = await f.Service.ReturnAsync(Seller, new("return-one", row.Id, result.Listing.Revision), false, Token); Assert.Equal("returned", returned.Listing.Status);
    }
    [Fact] public async Task ExpiryReturnsCustodyAndPreservesTheReceipt()
    {
        var f = await Setup(); var row = (await Listing(f)).Listing; f.Clock.Current = f.Clock.Current.AddDays(2); await f.Service.TickAsync("trade-test", Token); await f.Service.TickAsync("trade-test", Token);
        Assert.Equal("returned", (await f.Store.DetailAsync(Seller, row.Id, false, f.Executor.Availability, f.Clock.Current.UtcTicks, Token)).Listing.Status); Assert.Equal(2, f.Executor.Dispatches);
    }
    [Fact] public async Task OwnershipPolicyRevisionReceiverAndInsufficientFundsAreChecked()
    {
        var f = await Setup(); await Assert.ThrowsAsync<DemoException>(() => f.Service.CreateAsync(Seller, Create(f) with { AssetRevision = "stale" }, Token));
        await Assert.ThrowsAsync<DemoException>(() => f.Service.CreateAsync(Seller, Create(f) with { PolicyRevision = f.Revision + 1 }, Token));
        var row = (await Listing(f)).Listing;
        await Assert.ThrowsAsync<DemoException>(() => f.Service.BuyAsync(Seller, new("self-buy", row.Id, row.Revision, "72"), Token));
        await Assert.ThrowsAsync<DemoException>(() => f.Service.BuyAsync(Buyer, new("bad-target", row.Id, row.Revision, "other"), Token));
        await Assert.ThrowsAsync<DemoException>(() => f.Service.ReturnAsync(Buyer, new("steal-return", row.Id, row.Revision), false, Token));
        await using var db = Db(f.Options); var wallet = await db.Wallets.SingleAsync(x => x.Id == "trade-test:52", Token); wallet.Total = "1"; await db.SaveChangesAsync(Token);
        await Assert.ThrowsAsync<DemoException>(() => f.Service.BuyAsync(Buyer, new("no-funds", row.Id, row.Revision, "72"), Token));
    }
    [Fact] public async Task UnprovenNativeAdapterCannotReserveAssetsOrHoldShards()
    {
        var f = await Setup(); var service = new TradeService(f.Store, new UnavailableTradeExecutor(), f.Clock);
        await Assert.ThrowsAsync<DemoException>(() => service.CreateAsync(Seller, Create(f), Token)); await using var db = Db(f.Options); Assert.Empty(await db.TradeOperations.ToArrayAsync(Token));
    }
    [Fact] public async Task BuyAndReturnHaveOneWinnerAndGenericSettlementCannotBypassTrade()
    {
        var f=await Setup();var row=(await Listing(f)).Listing;
        async Task<bool> Buy(){try{await f.Service.BuyAsync(Buyer,new("race-buy",row.Id,row.Revision,"72"),Token);return true;}catch(DemoException){return false;}}
        async Task<bool> Return(){try{await f.Service.ReturnAsync(Seller,new("race-return",row.Id,row.Revision),false,Token);return true;}catch(DemoException){return false;}}
        Assert.Single(await Task.WhenAll(Buy(),Return()),x=>x);Assert.Equal(2,f.Executor.Dispatches);
        await using var db=Db(f.Options);var order=await db.ServiceOrders.SingleOrDefaultAsync(x=>x.Kind=="trade",Token);
        if(order is not null)await Assert.ThrowsAsync<DemoException>(()=>new MySqlServiceOrders(f.Options).UpdateAsync(order.Id,new("completed","Bypass"),"ADMIN","",f.Clock.Current.UtcTicks,Token,true));
    }
    [Fact] public async Task PolicyChangesInvalidateConfirmationAndAreAudited()
    {
        var f=await Setup();var admin=Seller with{IsAdmin=true};var policy=await f.Store.PolicyAsync("1",Token);
        await Assert.ThrowsAsync<DemoException>(()=>f.Store.SavePolicyAsync(Seller,new(policy,policy.Revision),Token));
        var changed=await f.Store.SavePolicyAsync(admin,new(policy with{Items=false},policy.Revision),Token);
        await Assert.ThrowsAsync<DemoException>(()=>f.Service.CreateAsync(Seller,Create(f),Token));
        await Assert.ThrowsAsync<DemoException>(()=>f.Store.SavePolicyAsync(admin,new(changed,policy.Revision),Token));
        await using var db=Db(f.Options);Assert.True(await db.Receipts.AnyAsync(x=>x.Action=="Trade:policy"&&x.ActorId==Seller.AccountId,Token));
    }
    [Theory][InlineData("-1")][InlineData("0")][InlineData("1.5")][InlineData("1e5")]
    public void InvalidAmountsCannotReachTheLedger(string amount) => Assert.Throws<DemoException>(() => TradeRules.Amount(amount, true));
}
