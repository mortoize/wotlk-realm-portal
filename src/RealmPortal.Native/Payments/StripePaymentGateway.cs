using System.Text.Json;
using RealmPortal.Contracts;
using RealmPortal.Native.Persistence;
using Stripe;
using Session=Stripe.Checkout.Session;
using SessionService=Stripe.Checkout.SessionService;
namespace RealmPortal.Native.Payments;

public sealed class StripePaymentGateway(PaymentConnection connection,HttpClient http):IPaymentGateway
{
 private SessionService Client()=>new(new StripeClient(connection.Secret,httpClient:new SystemNetHttpClient(http,maxNetworkRetries:0)));
 public async Task<ProviderCheckout> CreateAsync(PortalPaymentRow order,Uri returnBase,CancellationToken token)
 {
  var metadata=new Dictionary<string,string>{{"portal_order",order.Id}};
  try{
   var session=await Client().CreateAsync(new Stripe.Checkout.SessionCreateOptions{
    Mode="payment",AdaptivePricing=new(){Enabled=false},ClientReferenceId=order.Id,Metadata=metadata,PaymentIntentData=new(){Metadata=metadata},
    SuccessUrl=new Uri(returnBase,"wallet/return?order="+order.Id).AbsoluteUri,CancelUrl=new Uri(returnBase,"wallet/return?order="+order.Id+"&cancelled=true").AbsoluteUri,
    LineItems=[new(){Quantity=1,PriceData=new(){Currency=order.Currency.ToLowerInvariant(),UnitAmount=PaymentRules.StripeMinor(order.AmountMinor,order.Currency),ProductData=new(){Name=order.Name}}}]
   },new RequestOptions{IdempotencyKey=order.Id},token);
   if(string.IsNullOrEmpty(session.Id)||!Uri.TryCreate(session.Url,UriKind.Absolute,out var url)||url.Scheme!="https"||url.Host!="checkout.stripe.com"||url.UserInfo.Length!=0||!url.IsDefaultPort)throw new DemoException("A provider válasza nem érvényes.",503);
   return new(session.Id,url.AbsoluteUri);
  }catch(StripeException){throw new DemoException("A fizetési szolgáltató jelenleg nem érhető el.",503);}
 }
 public async Task<PaymentProof?> InspectAsync(PortalPaymentRow order,bool capture,CancellationToken token)
 {
  try{
   var session=await Client().GetAsync(order.ExternalId,new Stripe.Checkout.SessionGetOptions{Expand=["payment_intent.latest_charge"]},cancellationToken:token);
   if(session.Id!=order.ExternalId||session.ClientReferenceId!=order.Id||session.Metadata?.GetValueOrDefault("portal_order")!=order.Id||session.Livemode!=(order.Environment=="live"))throw new DemoException("A fizetés adatai nem egyeznek a rendeléssel.",409);
   if(session.PaymentStatus!="paid")return null;
   if(session.AmountTotal is not {} minor||minor!=PaymentRules.StripeMinor(order.AmountMinor,order.Currency)||session.Currency?.ToUpperInvariant()!=order.Currency||string.IsNullOrEmpty(session.PaymentIntentId))throw new DemoException("A fizetés adatai nem egyeznek a rendeléssel.",409);
   var intent=session.PaymentIntent;var charge=intent?.LatestCharge;
   if(intent is null||charge is null)throw new DemoException("A provider válasza nem érvényes.",503);
   if(intent.Id!=session.PaymentIntentId||intent.Metadata?.GetValueOrDefault("portal_order")!=order.Id||intent.Livemode!=(order.Environment=="live")||charge.PaymentIntentId!=intent.Id||charge.Livemode!=(order.Environment=="live"))throw new DemoException("A fizetés adatai nem egyeznek a rendeléssel.",409);
   if(intent.Status!="succeeded"||!charge.Paid||!charge.Captured)return null;
   if(intent.AmountReceived!=minor||intent.Currency?.ToUpperInvariant()!=order.Currency||charge.Amount!=minor||charge.AmountCaptured!=minor||charge.Currency?.ToUpperInvariant()!=order.Currency)throw new DemoException("A fizetés adatai nem egyeznek a rendeléssel.",409);
   return new(session.Id,session.PaymentIntentId,order.AmountMinor,order.Currency,charge.Refunded||charge.AmountRefunded>0||charge.Disputed?"review":"paid");
  }catch(StripeException){throw new DemoException("A fizetési szolgáltató jelenleg nem érhető el.",503);}
 }
 public Task<VerifiedPaymentEvent?> VerifyWebhookAsync(string body,IReadOnlyDictionary<string,string> headers,CancellationToken token)
 {
  token.ThrowIfCancellationRequested();
  try{
   var e=EventUtility.ConstructEvent(body,headers.GetValueOrDefault("Stripe-Signature")??"",connection.WebhookSecret,throwOnApiVersionMismatch:false);
   if(e.Livemode!=(connection.Environment=="live"))throw new DemoException("A webhook környezete eltér.",400);
   using var raw=JsonDocument.Parse(body);var data=raw.RootElement.GetProperty("data").GetProperty("object");
   if(e.Type is "checkout.session.completed" or "checkout.session.async_payment_succeeded")
   {
    if(data.GetProperty("payment_status").GetString()!="paid")return Task.FromResult<VerifiedPaymentEvent?>(null);
    var id=data.GetProperty("id").GetString()!;return Task.FromResult<VerifiedPaymentEvent?>(new(e.Id,id,new(id,data.GetProperty("payment_intent").GetString()!,0,"")));
   }
   if(e.Type is "charge.refunded" or "charge.dispute.created")
   {var id=data.GetProperty("payment_intent").GetString()!;return Task.FromResult<VerifiedPaymentEvent?>(new(e.Id,id,new(id,id,0,"","review")));}
   return Task.FromResult<VerifiedPaymentEvent?>(null);
  }catch(Exception e)when(e is StripeException or JsonException or KeyNotFoundException or InvalidOperationException){throw new DemoException("A webhook aláírása vagy tartalma nem érvényes.",400);}
 }
}
