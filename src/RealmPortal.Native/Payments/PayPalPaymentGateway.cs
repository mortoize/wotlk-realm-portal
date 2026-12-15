using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Newtonsoft.Json;
using PaypalServerSdk.Standard;
using PaypalServerSdk.Standard.Authentication;
using PaypalServerSdk.Standard.Models;
using RealmPortal.Contracts;
using RealmPortal.Native.Persistence;
namespace RealmPortal.Native.Payments;

public sealed class PayPalPaymentGateway(PaymentConnection connection,HttpClient http):IPaymentGateway
{
 private PaypalServerSdkClient Client()=>new PaypalServerSdkClient.Builder().Environment(connection.Environment=="live"?PaypalServerSdk.Standard.Environment.Production:PaypalServerSdk.Standard.Environment.Sandbox).ClientCredentialsAuth(new ClientCredentialsAuthModel.Builder(connection.ClientId,connection.Secret).Build()).HttpClientConfig(c=>c.HttpClientInstance(http).NumberOfRetries(0).Timeout(TimeSpan.FromSeconds(35))).Build();
 private static JsonDocument Document(object data)=>JsonDocument.Parse(JsonConvert.SerializeObject(data));
 public async Task<ProviderCheckout> CreateAsync(PortalPaymentRow order,Uri returnBase,CancellationToken token)
 {
  try{
   var response=await Client().OrdersController.CreateOrderAsync(new CreateOrderInput{PaypalRequestId=order.Id,Prefer="return=representation",Body=new OrderRequest{Intent=CheckoutPaymentIntent.Capture,PurchaseUnits=[new(){ReferenceId=order.Id,CustomId=order.Id,Amount=new(){CurrencyCode=order.Currency,MValue=PaymentRules.Major(order.AmountMinor,order.Currency)}}],ApplicationContext=new(){ReturnUrl=new Uri(returnBase,"wallet/return?order="+order.Id).AbsoluteUri,CancelUrl=new Uri(returnBase,"wallet/return?order="+order.Id+"&cancelled=true").AbsoluteUri,ShippingPreference=OrderApplicationContextShippingPreference.NoShipping,UserAction=OrderApplicationContextUserAction.PayNow}}},cancellationToken:token);
   using var json=Document(response.Data);var root=json.RootElement;var id=root.GetProperty("id").GetString()!;
   var href=root.GetProperty("links").EnumerateArray().First(x=>x.GetProperty("rel").GetString() is "approve" or "payer-action").GetProperty("href").GetString();
   var expected=order.Environment=="live"?"www.paypal.com":"www.sandbox.paypal.com";
   if(!Uri.TryCreate(href,UriKind.Absolute,out var url)||url.Scheme!="https"||url.Host!=expected||url.UserInfo.Length!=0||!url.IsDefaultPort)throw new DemoException("A provider válasza nem érvényes.",503);
   return new(id,url.AbsoluteUri);
  }catch(PaypalServerSdk.Standard.Exceptions.ApiException){throw new DemoException("A fizetési szolgáltató jelenleg nem érhető el.",503);}catch(Exception e)when(e is System.Text.Json.JsonException or KeyNotFoundException or InvalidOperationException){throw new DemoException("A provider válasza nem érvényes.",503);}
 }
 public async Task<PaymentProof?> InspectAsync(PortalPaymentRow order,bool capture,CancellationToken token)
 {
  try{
   var client=Client();var response=await client.OrdersController.GetOrderAsync(new GetOrderInput{Id=order.ExternalId!},cancellationToken:token);
   using var initial=Document(response.Data);
   var initialRoot=initial.RootElement;var initialUnits=initialRoot.GetProperty("purchase_units").EnumerateArray().ToArray();
   if(initialRoot.GetProperty("id").GetString()!=order.ExternalId||initialUnits.Length!=1||initialUnits[0].GetProperty("custom_id").GetString()!=order.Id||initialUnits[0].GetProperty("amount").GetProperty("currency_code").GetString()!=order.Currency||PaymentRules.Minor(initialUnits[0].GetProperty("amount").GetProperty("value").GetString()!,order.Currency)!=order.AmountMinor)throw new DemoException("A fizetés adatai nem egyeznek a rendeléssel.",409);
   if(capture&&initial.RootElement.GetProperty("status").GetString()=="APPROVED")response=await client.OrdersController.CaptureOrderAsync(new CaptureOrderInput{Id=order.ExternalId!,PaypalRequestId=order.Id+"-cap",Prefer="return=representation"},cancellationToken:token);
   using var json=Document(response.Data);var root=json.RootElement;
   if(root.GetProperty("id").GetString()!=order.ExternalId)throw new DemoException("A fizetés adatai nem egyeznek a rendeléssel.",409);
   if(root.GetProperty("status").GetString()!="COMPLETED")return null;
   var units=root.GetProperty("purchase_units").EnumerateArray().ToArray();if(units.Length!=1||units[0].GetProperty("custom_id").GetString()!=order.Id)throw new DemoException("A fizetés adatai nem egyeznek a rendeléssel.",409);
   var captures=units[0].GetProperty("payments").GetProperty("captures").EnumerateArray().ToArray();if(captures.Length!=1)return null;var item=captures[0];var status=item.GetProperty("status").GetString();
   if(status is not ("COMPLETED" or "REFUNDED" or "PARTIALLY_REFUNDED"))return null;
   var amount=item.GetProperty("amount");var currency=amount.GetProperty("currency_code").GetString()!;var minor=PaymentRules.Minor(amount.GetProperty("value").GetString()!,currency);
   return new(order.ExternalId!,item.GetProperty("id").GetString()!,minor,currency,status=="COMPLETED"?"paid":"review");
  }catch(PaypalServerSdk.Standard.Exceptions.ApiException){throw new DemoException("A fizetési szolgáltató jelenleg nem érhető el.",503);}catch(Exception e)when(e is System.Text.Json.JsonException or KeyNotFoundException or InvalidOperationException){throw new DemoException("A provider válasza nem érvényes.",503);}
 }
 public async Task<VerifiedPaymentEvent?> VerifyWebhookAsync(string body,IReadOnlyDictionary<string,string> headers,CancellationToken token)
 {try{return await VerifyWebhookCore(body,headers,token);}catch(Exception e)when(e is System.Text.Json.JsonException or KeyNotFoundException or InvalidOperationException){throw new DemoException("A webhook aláírása vagy tartalma nem érvényes.",400);}}
 private async Task<VerifiedPaymentEvent?> VerifyWebhookCore(string body,IReadOnlyDictionary<string,string> headers,CancellationToken token)
 {
  if(string.IsNullOrEmpty(connection.WebhookId))throw new DemoException("A provider webhook nincs beállítva.",503);
  var api=connection.Environment=="live"?"https://api-m.paypal.com":"https://api-m.sandbox.paypal.com";
  using var oauth=new HttpRequestMessage(HttpMethod.Post,api+"/v1/oauth2/token"){Content=new FormUrlEncodedContent(new Dictionary<string,string>{{"grant_type","client_credentials"}})};oauth.Headers.Authorization=new AuthenticationHeaderValue("Basic",Convert.ToBase64String(Encoding.UTF8.GetBytes(connection.ClientId+":"+connection.Secret)));
  using var auth=await http.SendAsync(oauth,token);auth.EnsureSuccessStatusCode();using var access=JsonDocument.Parse(await auth.Content.ReadAsStringAsync(token));
  using var json=JsonDocument.Parse(body);
  using var check=new HttpRequestMessage(HttpMethod.Post,api+"/v1/notifications/verify-webhook-signature"){Content=JsonContent.Create(new{auth_algo=headers.GetValueOrDefault("PAYPAL-AUTH-ALGO"),cert_url=headers.GetValueOrDefault("PAYPAL-CERT-URL"),transmission_id=headers.GetValueOrDefault("PAYPAL-TRANSMISSION-ID"),transmission_sig=headers.GetValueOrDefault("PAYPAL-TRANSMISSION-SIG"),transmission_time=headers.GetValueOrDefault("PAYPAL-TRANSMISSION-TIME"),webhook_id=connection.WebhookId,webhook_event=json.RootElement})};check.Headers.Authorization=new AuthenticationHeaderValue("Bearer",access.RootElement.GetProperty("access_token").GetString());
  using var verified=await http.SendAsync(check,token);verified.EnsureSuccessStatusCode();using var result=JsonDocument.Parse(await verified.Content.ReadAsStringAsync(token));if(result.RootElement.GetProperty("verification_status").GetString()!="SUCCESS")throw new DemoException("A webhook aláírása vagy tartalma nem érvényes.",400);
  var root=json.RootElement;var type=root.GetProperty("event_type").GetString();if(type is not ("CHECKOUT.ORDER.APPROVED" or "PAYMENT.CAPTURE.COMPLETED" or "PAYMENT.CAPTURE.REFUNDED" or "CUSTOMER.DISPUTE.CREATED"))return null;
  var resource=root.GetProperty("resource");string? external=type=="CHECKOUT.ORDER.APPROVED"?resource.GetProperty("id").GetString():null;
  if(resource.TryGetProperty("supplementary_data",out var supplementary)&&supplementary.TryGetProperty("related_ids",out var related)){if(related.TryGetProperty("order_id",out var order))external=order.GetString();else if(related.TryGetProperty("capture_id",out var cap))external=cap.GetString();}
  if(external is null&&type=="CUSTOMER.DISPUTE.CREATED"&&resource.TryGetProperty("disputed_transactions",out var transactions))external=transactions.EnumerateArray().FirstOrDefault().GetProperty("seller_transaction_id").GetString();
  if(string.IsNullOrEmpty(external))throw new DemoException("A webhook tartalma nem érvényes.",400);
  return new(root.GetProperty("id").GetString()!,external,new(external,resource.GetProperty("id").GetString()!,0,"",type=="CHECKOUT.ORDER.APPROVED"?"approved":type=="PAYMENT.CAPTURE.COMPLETED"?"paid":"review"));
 }
}
public sealed class PaymentGatewayFactory(HttpClient http):IPaymentGatewayFactory
{
 public IPaymentGateway Create(PaymentConnection connection)=>connection.ProviderId switch{"paypal"=>new PayPalPaymentGateway(connection,http),"stripe"=>new StripePaymentGateway(connection,http),_=>throw new DemoException("Ez a fizetési megoldás még nem érhető el.",501)};
}
