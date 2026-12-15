using RealmPortal.Contracts;
namespace RealmPortal.Web.Services;
public static class PaymentEndpoints
{
 public static void MapPaymentWebhooks(this WebApplication app)
 {
  app.MapPost("/payments/webhook/{provider}",async(string provider,HttpRequest request,IPortalPayments payments)=>
  {
   if(provider is not ("paypal" or "stripe"))return Results.NotFound();
   if(request.ContentLength>262144)return Results.StatusCode(413);
   using var reader=new StreamReader(request.Body,System.Text.Encoding.UTF8);var chars=new char[262145];var count=await reader.ReadBlockAsync(chars.AsMemory(),request.HttpContext.RequestAborted);if(count>262144)return Results.StatusCode(413);
   var allowed=provider=="stripe"?new[]{"Stripe-Signature"}:new[]{"PAYPAL-AUTH-ALGO","PAYPAL-CERT-URL","PAYPAL-TRANSMISSION-ID","PAYPAL-TRANSMISSION-SIG","PAYPAL-TRANSMISSION-TIME"};
   var headers=allowed.Where(h=>request.Headers.ContainsKey(h)).ToDictionary(h=>h,h=>request.Headers[h].ToString(),StringComparer.OrdinalIgnoreCase);
   if(headers.Count!=allowed.Length||headers.Values.Any(string.IsNullOrWhiteSpace))return Results.BadRequest();
   try{return Results.Ok(await payments.ReceivePaymentWebhookAsync(provider,new string(chars,0,count),headers,request.HttpContext.RequestAborted));}
   catch(DemoException e){return Results.Json(new{error=e.Message},statusCode:e.StatusCode);}
   catch(Exception e)when(e is HttpRequestException or TaskCanceledException){return Results.StatusCode(503);}
  }).AllowAnonymous().DisableAntiforgery();
 }
}
