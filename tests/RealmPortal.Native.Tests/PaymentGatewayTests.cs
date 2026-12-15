using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using RealmPortal.Contracts;
using RealmPortal.Native.Payments;
using RealmPortal.Native.Persistence;
using Xunit;
namespace RealmPortal.Native.Tests;

public sealed class PaymentGatewayTests
{
 private static CancellationToken Token=>TestContext.Current.CancellationToken;
 private static PortalPaymentRow Order(string provider="stripe",string currency="EUR",long amount=1234)=>new(){Id="0123456789abcdef0123456789abcdef",ProviderId=provider,Environment="sandbox",ExternalId=provider=="stripe"?"cs_test_order":"PP-ORDER",Name="50 SHARD",Currency=currency,AmountMinor=amount};
 private static PaymentConnection Connection(string provider="stripe")=>new(provider,"sandbox","merchant","sk_test_secret","WH-test","whsec_test");
 private const string OAuth="{\"access_token\":\"token\",\"token_type\":\"Bearer\",\"expires_in\":300}";
 private sealed class Stub(params string[] replies):HttpMessageHandler
 {
  public readonly List<(string Method,string Uri,string Body,Dictionary<string,string> Headers)> Requests=[];
  protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
  {Requests.Add((request.Method.Method,request.RequestUri!.AbsoluteUri,request.Content is null?"":await request.Content.ReadAsStringAsync(token),request.Headers.ToDictionary(h=>h.Key,h=>string.Join(",",h.Value),StringComparer.OrdinalIgnoreCase)));Assert.True(Requests.Count<=replies.Length,"Unexpected extra provider request");return new(HttpStatusCode.OK){RequestMessage=request,Content=new StringContent(replies[Requests.Count-1],Encoding.UTF8,"application/json")};}
 }
 [Fact] public async Task StripeSdkCreatesHostedCheckoutWithFrozenPriceAndStableIdempotency()
 {
  var stub=new Stub("{\"id\":\"cs_test_order\",\"object\":\"checkout.session\",\"url\":\"https://checkout.stripe.com/c/pay/test\"}");
  var order=Order(currency:"HUF",amount:1500);var result=await new StripePaymentGateway(Connection(),new(stub)).CreateAsync(order,new("https://portal.example"),Token);
  Assert.Equal("cs_test_order",result.Id);var r=Assert.Single(stub.Requests);Assert.Equal("POST",r.Method);Assert.Equal("https://api.stripe.com/v1/checkout/sessions",r.Uri);Assert.Equal(order.Id,r.Headers["Idempotency-Key"]);
  var form=r.Body.Split('&').Select(v=>v.Split('=',2)).ToDictionary(x=>WebUtility.UrlDecode(x[0]),x=>WebUtility.UrlDecode(x[1]));Assert.Equal("false",form["adaptive_pricing[enabled]"]);Assert.Equal("150000",form["line_items[0][price_data][unit_amount]"]);Assert.Equal("huf",form["line_items[0][price_data][currency]"]);Assert.Equal(order.Id,form["client_reference_id"]);Assert.Equal("https://portal.example/wallet/return?order="+order.Id,form["success_url"]);
 }
 [Fact] public async Task StripeSdkRejectsForeignCheckoutHosts()
 {var stub=new Stub("{\"id\":\"cs_test_order\",\"url\":\"https://checkout.stripe.com.evil.example/pay\"}");Assert.Equal(503,(await Assert.ThrowsAsync<DemoException>(()=>new StripePaymentGateway(Connection(),new(stub)).CreateAsync(Order(),new("https://portal.example"),Token))).StatusCode);}
 [Theory][InlineData("unpaid",false,1234,"EUR",false)][InlineData("paid",false,1234,"EUR",true)][InlineData("paid",true,1234,"EUR",false)][InlineData("paid",false,1235,"EUR",false)][InlineData("paid",false,1234,"USD",false)]
 public async Task StripeSdkInspectsPaymentStatusEnvironmentAndExactAmounts(string status,bool live,long amount,string currency,bool credits)
 {
  var o=Order();var json=JsonSerializer.Serialize(new{id=o.ExternalId,@object="checkout.session",client_reference_id=o.Id,metadata=new{portal_order=o.Id},livemode=live,payment_status=status,amount_total=amount,currency,payment_intent=StripeIntent(o.Id,amount,currency)});var gateway=new StripePaymentGateway(Connection(),new(new Stub(json)));
  if(status=="unpaid")Assert.Null(await gateway.InspectAsync(o,true,Token));else if(credits)Assert.Equal(new PaymentProof("cs_test_order","pi_test",1234,"EUR"),await gateway.InspectAsync(o,true,Token));else Assert.Equal(409,(await Assert.ThrowsAsync<DemoException>(()=>gateway.InspectAsync(o,true,Token))).StatusCode);
 }

 private static object StripeIntent(string order,long amount=1234,string currency="EUR",bool refunded=false,bool disputed=false,long refundedAmount=0)=>new{id="pi_test",@object="payment_intent",status="succeeded",currency=currency.ToLowerInvariant(),amount_received=amount,metadata=new{portal_order=order},latest_charge=new{id="ch_test",@object="charge",payment_intent="pi_test",paid=true,captured=true,amount,amount_captured=amount,currency=currency.ToLowerInvariant(),livemode=false,refunded,amount_refunded=refunded?amount:refundedAmount,disputed}};
 [Theory][InlineData(true,false,0)][InlineData(false,true,0)][InlineData(false,false,1)]
 public async Task StripeInspectionMarksAlreadyRefundedOrDisputedCapturesForReview(bool refunded,bool disputed,long refundedAmount)
 {var o=Order();var json=JsonSerializer.Serialize(new{id=o.ExternalId,@object="checkout.session",client_reference_id=o.Id,metadata=new{portal_order=o.Id},livemode=false,payment_status="paid",amount_total=1234,currency="eur",payment_intent=StripeIntent(o.Id,refunded:refunded,disputed:disputed,refundedAmount:refundedAmount)});var stub=new Stub(json);var proof=await new StripePaymentGateway(Connection(),new(stub)).InspectAsync(o,true,Token);Assert.Equal(new PaymentProof("cs_test_order","pi_test",1234,"EUR","review"),proof);Assert.Contains("payment_intent.latest_charge",WebUtility.UrlDecode(Assert.Single(stub.Requests).Uri));}
 [Fact]public async Task StripeInspectionCannotCreditWithoutVerifiedCapture()
 {var o=Order();var json=JsonSerializer.Serialize(new{id=o.ExternalId,@object="checkout.session",client_reference_id=o.Id,metadata=new{portal_order=o.Id},livemode=false,payment_status="paid",amount_total=1234,currency="eur",payment_intent="pi_test"});Assert.Equal(503,(await Assert.ThrowsAsync<DemoException>(()=>new StripePaymentGateway(Connection(),new(new Stub(json))).InspectAsync(o,true,Token))).StatusCode);}

 [Theory][InlineData("intent-amount")][InlineData("intent-currency")][InlineData("intent-order")][InlineData("charge-amount")][InlineData("charge-currency")][InlineData("charge-intent")][InlineData("charge-live")]
 public async Task StripeInspectionRejectsMismatchedExpandedCapture(string mismatch)
 {var o=Order();var node=System.Text.Json.Nodes.JsonNode.Parse(JsonSerializer.Serialize(new{id=o.ExternalId,@object="checkout.session",client_reference_id=o.Id,metadata=new{portal_order=o.Id},livemode=false,payment_status="paid",amount_total=1234,currency="eur",payment_intent=StripeIntent(o.Id)}))!;var pi=node["payment_intent"]!;var charge=pi["latest_charge"]!;switch(mismatch){case "intent-amount":pi["amount_received"]=1235;break;case "intent-currency":pi["currency"]="usd";break;case "intent-order":pi["metadata"]!["portal_order"]="other-order";break;case "charge-amount":charge["amount_captured"]=1233;break;case "charge-currency":charge["currency"]="usd";break;case "charge-intent":charge["payment_intent"]="pi_other";break;case "charge-live":charge["livemode"]=true;break;}Assert.Equal(409,(await Assert.ThrowsAsync<DemoException>(()=>new StripePaymentGateway(Connection(),new(new Stub(node.ToJsonString()))).InspectAsync(o,true,Token))).StatusCode);}
 private static Dictionary<string,string> Signature(string body,string secret="whsec_test",long? timestamp=null)
 {var t=timestamp??DateTimeOffset.UtcNow.ToUnixTimeSeconds();var sig=Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret),Encoding.UTF8.GetBytes(t+"."+body))).ToLowerInvariant();return new(){{"Stripe-Signature",$"t={t},v1={sig}"}};}
 private static string StripeEvent(bool live=false)=>JsonSerializer.Serialize(new{id="evt_1",@object="event",type="checkout.session.completed",livemode=live,data=new{@object=new{id="cs_test_order",@object="checkout.session",payment_status="paid",payment_intent="pi_test"}}});
 [Fact]public async Task StripeWebhookRequiresFreshUntamperedSignatureAndMatchingEnvironment()
 {
  var gateway=new StripePaymentGateway(Connection(),new(new Stub()));var body=StripeEvent();var e=await gateway.VerifyWebhookAsync(body,Signature(body),Token);Assert.Equal("evt_1",e!.Id);Assert.Equal("cs_test_order",e.ExternalId);
  foreach(var pair in new[]{(body+" ",Signature(body)),(body,Signature(body,"wrong")),(body,Signature(body,timestamp:DateTimeOffset.UtcNow.ToUnixTimeSeconds()-600)),(StripeEvent(true),Signature(StripeEvent(true)))})Assert.Equal(400,(await Assert.ThrowsAsync<DemoException>(()=>gateway.VerifyWebhookAsync(pair.Item1,pair.Item2,Token))).StatusCode);
 }
 [Fact]public async Task PayPalSdkCreatesOrderWithExactAmountAndIdempotency()
 {
  var stub=new Stub(OAuth,"{\"id\":\"PP-ORDER\",\"status\":\"CREATED\",\"links\":[{\"rel\":\"approve\",\"href\":\"https://www.sandbox.paypal.com/checkoutnow?token=PP-ORDER\",\"method\":\"GET\"}]}");var o=Order("paypal");var result=await new PayPalPaymentGateway(Connection("paypal"),new(stub)).CreateAsync(o,new("https://portal.example"),Token);Assert.Equal("PP-ORDER",result.Id);Assert.Equal(2,stub.Requests.Count);var r=stub.Requests[1];Assert.Equal("POST",r.Method);Assert.EndsWith("/v2/checkout/orders",r.Uri);Assert.Equal(o.Id,r.Headers["PayPal-Request-Id"]);using var body=JsonDocument.Parse(r.Body);var unit=Assert.Single(body.RootElement.GetProperty("purchase_units").EnumerateArray());Assert.Equal(o.Id,unit.GetProperty("custom_id").GetString());Assert.Equal("12.34",unit.GetProperty("amount").GetProperty("value").GetString());Assert.Equal("EUR",unit.GetProperty("amount").GetProperty("currency_code").GetString());
 }
 [Fact]public async Task PayPalSdkRejectsMismatchedOrderBeforeCapture()
 {
  var o=Order("paypal");var json=JsonSerializer.Serialize(new{id=o.ExternalId,status="APPROVED",purchase_units=new[]{new{custom_id="someone-else",amount=new{currency_code="EUR",value="12.34"}}}});var stub=new Stub(OAuth,json);Assert.Equal(409,(await Assert.ThrowsAsync<DemoException>(()=>new PayPalPaymentGateway(Connection("paypal"),new(stub)).InspectAsync(o,true,Token))).StatusCode);Assert.Equal(2,stub.Requests.Count);Assert.DoesNotContain(stub.Requests,r=>r.Uri.EndsWith("/capture"));
 }
 [Fact]public async Task PayPalSdkCapturesApprovedOrderWithStableKeyAndVerifiesCapture()
 {
  var o=Order("paypal");var unit=new{custom_id=o.Id,amount=new{currency_code="EUR",value="12.34"},payments=new{captures=new[]{new{id="CAPTURE-1",status="COMPLETED",amount=new{currency_code="EUR",value="12.34"}}}}};var approved=JsonSerializer.Serialize(new{id=o.ExternalId,status="APPROVED",purchase_units=new[]{unit}});var captured=JsonSerializer.Serialize(new{id=o.ExternalId,status="COMPLETED",purchase_units=new[]{unit}});var stub=new Stub(OAuth,approved,captured);Assert.Equal(new PaymentProof("PP-ORDER","CAPTURE-1",1234,"EUR"),await new PayPalPaymentGateway(Connection("paypal"),new(stub)).InspectAsync(o,true,Token));Assert.Equal(3,stub.Requests.Count);Assert.EndsWith("/PP-ORDER/capture",stub.Requests[2].Uri);Assert.Equal(o.Id+"-cap",stub.Requests[2].Headers["PayPal-Request-Id"]);
 }
 [Theory][InlineData("SUCCESS",true)][InlineData("FAILURE",false)]
 public async Task PayPalWebhookDelegatesSignatureVerificationOnlyToPayPal(string status,bool accepted)
 {
  var stub=new Stub(OAuth,"{\"verification_status\":\""+status+"\"}");var body="{\"id\":\"WH-EVENT\",\"event_type\":\"PAYMENT.CAPTURE.COMPLETED\",\"resource\":{\"id\":\"CAPTURE-1\",\"supplementary_data\":{\"related_ids\":{\"order_id\":\"PP-ORDER\"}}}}";var gateway=new PayPalPaymentGateway(Connection("paypal"),new(stub));var headers=new Dictionary<string,string>{{"PAYPAL-CERT-URL","https://untrusted.invalid/cert"}};
  if(accepted){var e=await gateway.VerifyWebhookAsync(body,headers,Token);Assert.Equal("WH-EVENT",e!.Id);Assert.Equal("PP-ORDER",e.ExternalId);}else Assert.Equal(400,(await Assert.ThrowsAsync<DemoException>(()=>gateway.VerifyWebhookAsync(body,headers,Token))).StatusCode);
  Assert.Equal(2,stub.Requests.Count);Assert.All(stub.Requests,r=>Assert.StartsWith("https://api-m.sandbox.paypal.com/",r.Uri));using var request=JsonDocument.Parse(stub.Requests[1].Body);Assert.Equal("WH-test",request.RootElement.GetProperty("webhook_id").GetString());
 }
 [Fact]public void StripeHufProviderLimitRejectsOverflowBeforeCheckout()
 {Assert.Equal(99999900,PaymentRules.StripeMinor(999999,"HUF"));Assert.Throws<DemoException>(()=>PaymentRules.StripeMinor(1000000,"HUF"));}
}
