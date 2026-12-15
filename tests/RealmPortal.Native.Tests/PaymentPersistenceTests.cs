using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using RealmPortal.Contracts;
using RealmPortal.Native.Payments;
using RealmPortal.Native.Persistence;
using Xunit;
namespace RealmPortal.Native.Tests;

[Collection("PortalMySql")]
public sealed class PaymentPersistenceTests
{
 private static CancellationToken Token=>TestContext.Current.CancellationToken;
 private static readonly NativeOptions Native=new(){SecretsKey=new string('a',64),Realms=[new(){Id=1,Host="world",CharacterDatabase="characters",WorldDatabase="world"}]};
 private static PortalDataOptions Options()
 {var value=Environment.GetEnvironmentVariable("PORTAL_TEST_MYSQL");Assert.SkipWhen(string.IsNullOrEmpty(value),"Set local PORTAL_TEST_MYSQL.");var cs=new MySqlConnectionStringBuilder(value);Assert.Equal("realmportal_tests",cs.Database);Assert.Contains(cs.Server,new[]{"127.0.0.1","localhost"});Assert.Equal(17831u,cs.Port);return new(){ConnectionString=value!,ApplyMigrations=true};}
 private static PortalDbContext Context(PortalDataOptions o)=>new(new DbContextOptionsBuilder<PortalDbContext>().UseMySql(o.ConnectionString,new MySqlServerVersion(new Version(8,4,0))).Options);
 private static async Task<(PortalPayments Service,NativePortalState State,MySqlPaymentRepository Repo,FakeGateway Gateway,PortalDataOptions Options)> Setup()
 {
  var o=Options();await using(var db=Context(o)){await db.Database.MigrateAsync(Token);await db.PaymentEvents.ExecuteDeleteAsync(Token);await db.Ledger.ExecuteDeleteAsync(Token);await db.Payments.ExecuteDeleteAsync(Token);await db.Wallets.ExecuteDeleteAsync(Token);await db.Packages.ExecuteDeleteAsync(Token);}
  var state=new NativePortalState(Native,new MySqlPortalDocumentStore(Native,o));await state.Read(Token);
  await state.Update(d=>{d.Settings=d.Settings with{Payments=new("EUR",[new("test","Test package","50","12.34",true)]),Providers=d.Settings.Providers.Select(p=>p.Id is "dummy" or "paypal" or "stripe"?p with{Enabled=true,ClientId="test-client",WebhookId="WH-test",Environment="sandbox"}:p).ToArray()};d.Secrets["provider:paypal"]=state.Protect("private-paypal-secret");d.Secrets["provider:stripe"]=state.Protect("sk_test_private");d.Secrets["webhook:stripe"]=state.Protect("whsec_private");},Token);
  var repo=new MySqlPaymentRepository(o);var gateway=new FakeGateway();return(new(state,repo,gateway,new(){PublicBaseUrl="https://portal.example"},TimeProvider.System),state,repo,gateway,o);
 }
 private static PortalActor Alice=>new("test-auth","42","ALICE",false);
 [Fact]public async Task PaymentJournalCreditsDummyOnceWithoutPaymentData()
 {var s=await Setup();var r=new StartPaymentRequest("dummy-same","dummy",Shards:"9007199254740993");await Task.WhenAll(Enumerable.Range(0,12).Select(_=>s.Service.StartAsync(Alice,r,Token)));var c=await s.Service.CatalogAsync(Alice,Token);Assert.Equal(new WalletInfo("9007199254740993","0","9007199254740993"),c.Wallet);Assert.Single(c.Ledger);Assert.Equal("completed",Assert.Single(c.Orders).Status);Assert.Equal(0,s.Gateway.Creates);Assert.DoesNotContain("private",JsonSerializer.Serialize(c));}
 [Fact]public async Task PaymentJournalRejectsConflictingRequestsAndCrossAccountAccess()
 {var s=await Setup();var r=new StartPaymentRequest("request-one","dummy",Shards:"10");var order=await s.Service.StartAsync(Alice,r,Token);Assert.Equal(409,(await Assert.ThrowsAsync<DemoException>(()=>s.Service.StartAsync(Alice,r with{Shards="11"},Token))).StatusCode);var other=Alice with{AccountId="43"};Assert.Equal("0",(await s.Service.CatalogAsync(other,Token)).Wallet.Total);Assert.Equal("0",(await s.Service.CatalogAsync(Alice with{AuthDomainId="other-auth"},Token)).Wallet.Total);Assert.Equal(404,(await Assert.ThrowsAsync<DemoException>(()=>s.Service.RefreshAsync(other,order.Id,Token))).StatusCode);Assert.Single((await s.Service.CatalogAsync(Alice,Token)).Ledger);}
 [Fact]public async Task PaymentCheckoutFreezesCurrencyAmountAndResumesUnknownCreation()
 {var s=await Setup();s.Gateway.FailCreate=true;var r=new StartPaymentRequest("unknown-create","paypal","test");await Assert.ThrowsAsync<HttpRequestException>(()=>s.Service.StartAsync(Alice,r,Token));await s.State.Update(d=>d.Settings=d.Settings with{Payments=new("USD",[]),Providers=d.Settings.Providers.Select(p=>p with{Enabled=false}).ToArray()},Token);s.Gateway.FailCreate=false;var order=await s.Service.StartAsync(Alice,r,Token);Assert.Equal("EUR",order.Currency);Assert.Equal("12.34",order.Amount);Assert.Equal("50",order.Shards);Assert.Equal("pending",order.Status);Assert.Equal(2,s.Gateway.Creates);Assert.Equal("0",(await s.Service.CatalogAsync(Alice,Token)).Wallet.Total);}
 [Fact]public async Task PaymentReturnNeverCreditsUnpaidOrMismatchedAmounts()
 {var s=await Setup();var order=await s.Service.StartAsync(Alice,new("request-unpaid","stripe","test"),Token);await s.Service.RefreshAsync(Alice,order.Id,Token);Assert.Equal("0",(await s.Service.CatalogAsync(Alice,Token)).Wallet.Total);s.Gateway.Paid=true;s.Gateway.WrongAmount=true;Assert.Equal(409,(await Assert.ThrowsAsync<DemoException>(()=>s.Service.RefreshAsync(Alice,order.Id,Token))).StatusCode);s.Gateway.WrongAmount=false;s.Gateway.WrongCurrency=true;Assert.Equal(409,(await Assert.ThrowsAsync<DemoException>(()=>s.Service.RefreshAsync(Alice,order.Id,Token))).StatusCode);Assert.Empty((await s.Service.CatalogAsync(Alice,Token)).Ledger);}
 [Fact]public async Task PaymentWebhookAndReturnRaceCreditExactlyOnce()
 {var s=await Setup();var order=await s.Service.StartAsync(Alice,new("request-race","stripe","test"),Token);s.Gateway.Paid=true;var headers=new Dictionary<string,string>{{"Stripe-Signature","test"}};var tasks=Enumerable.Range(0,12).Select(async i=>{if(i%2==0)await s.Service.RefreshAsync(Alice,order.Id,Token);else await s.Service.WebhookAsync("stripe","body",headers,Token);});await Task.WhenAll(tasks);var c=await s.Service.CatalogAsync(Alice,Token);Assert.Equal(new WalletInfo("50","0","50"),c.Wallet);Assert.Single(c.Ledger);Assert.Equal("completed",Assert.Single(c.Orders).Status);Assert.True((await s.Service.WebhookAsync("stripe","body",headers,Token)).Duplicate);Assert.Equal(409,(await Assert.ThrowsAsync<DemoException>(()=>s.Service.WebhookAsync("stripe","changed-body",headers,Token))).StatusCode);}
 [Fact]public async Task PaymentRefundReviewHoldsCreditsWithoutRecrediting()
 {var s=await Setup();var order=await s.Service.StartAsync(Alice,new("request-review","stripe","test"),Token);s.Gateway.Paid=true;await s.Service.RefreshAsync(Alice,order.Id,Token);s.Gateway.Review=true;await s.Service.WebhookAsync("stripe","refund",new Dictionary<string,string>{{"Stripe-Signature","test"}},Token);await s.Service.RefreshAsync(Alice,order.Id,Token);var c=await s.Service.CatalogAsync(Alice,Token);Assert.Equal(new WalletInfo("50","50","0"),c.Wallet);Assert.Single(c.Ledger);Assert.Equal("review",Assert.Single(c.Orders).Status);}
 [Fact]public async Task PaymentConfigurationPersistsCurrencyPackagesAndProtectedWebhooks()
 {var s=await Setup();await s.State.Update(d=>d.Settings=d.Settings with{Policies=new(ShowArmoryBots:true),Payments=new("HUF",[new("huf","HUF package","30","1500",true)])},Token);var reopened=new NativePortalState(Native,new MySqlPortalDocumentStore(Native,s.Options));var d=await reopened.Read(Token);Assert.True(d.Settings.Policies!.ShowArmoryBots);Assert.Equal("HUF",d.Settings.Payments!.Currency);Assert.Equal(new ShardPackage("huf","HUF package","30","1500",true),Assert.Single(d.Settings.Payments.Packages!));Assert.Equal("whsec_private",reopened.Unprotect(d.Secrets["webhook:stripe"]));await using var db=Context(s.Options);Assert.DoesNotContain("whsec_private",(await db.Secrets.SingleAsync(x=>x.Id=="webhook:stripe",Token)).Ciphertext);}
 [Fact]public async Task PaymentTransactionUniquenessRollsBackTheWholeCredit()
 {var s=await Setup();var one=await s.Service.StartAsync(Alice,new("request-tx-one","stripe","test"),Token);var two=await s.Service.StartAsync(Alice,new("request-tx-two","stripe","test"),Token);var a=(await s.Repo.FindAsync(one.Id,Token))!;var b=(await s.Repo.FindAsync(two.Id,Token))!;await s.Repo.ApplyAsync(a.Id,new(a.ExternalId!,"same-transaction",a.AmountMinor,a.Currency),"one","hash1",1,Token);await Assert.ThrowsAsync<DbUpdateException>(()=>s.Repo.ApplyAsync(b.Id,new(b.ExternalId!,"same-transaction",b.AmountMinor,b.Currency),"two","hash2",2,Token));var c=await s.Service.CatalogAsync(Alice,Token);Assert.Equal("50",c.Wallet.Total);Assert.Single(c.Ledger);Assert.Equal("pending",(await s.Repo.FindAsync(b.Id,Token))!.Status);}
 [Fact]public async Task InvalidPaymentInputNeverReservesAnOrder()
 {var s=await Setup();foreach(var request in new[]{new StartPaymentRequest("bad1","other"),new("bad2","dummy",Shards:"-1"),new("bad3","dummy",Shards:"0"),new("bad4","dummy","test","10"),new("bad5","stripe","missing")})await Assert.ThrowsAsync<DemoException>(()=>s.Service.StartAsync(Alice,request,Token));await using var db=Context(s.Options);Assert.Equal(0,await db.Payments.CountAsync(Token));}
 private sealed class FakeGateway:IPaymentGateway,IPaymentGatewayFactory
 {
  public int Creates;public bool FailCreate,Paid,WrongAmount,WrongCurrency,Review;private PortalPaymentRow? latest;
  public IPaymentGateway Create(PaymentConnection connection)=>this;
  public Task<ProviderCheckout> CreateAsync(PortalPaymentRow order,Uri returnBase,CancellationToken token){Interlocked.Increment(ref Creates);if(FailCreate)throw new HttpRequestException("unknown");latest=order;return Task.FromResult(new ProviderCheckout("external-"+order.Id,"https://checkout.stripe.com/test"));}
  public Task<PaymentProof?> InspectAsync(PortalPaymentRow order,bool capture,CancellationToken token)=>Task.FromResult<PaymentProof?>(Paid?new(order.ExternalId!,"transaction-"+order.Id,WrongAmount?order.AmountMinor+1:order.AmountMinor,WrongCurrency?"USD":order.Currency):null);
  public Task<VerifiedPaymentEvent?> VerifyWebhookAsync(string body,IReadOnlyDictionary<string,string> headers,CancellationToken token)=>Task.FromResult<VerifiedPaymentEvent?>(new("event1",latest!.ExternalId??"external-"+latest.Id,new("ignored","ignored",0,"",Review?"review":"paid")));
 }
}
