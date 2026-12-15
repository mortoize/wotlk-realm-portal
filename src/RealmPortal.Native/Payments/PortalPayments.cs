using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using RealmPortal.Contracts;
using RealmPortal.Native.Persistence;
namespace RealmPortal.Native.Payments;

public sealed class PortalPayments(NativePortalState state,IPaymentRepository repository,IPaymentGatewayFactory gateways,PaymentOptions options,TimeProvider time)
{
 public static string ActorKey(PortalActor actor)=>actor.AuthDomainId+":"+actor.AccountId;
 public async Task<PaymentCatalog> CatalogAsync(PortalActor actor,CancellationToken token)
 {
  var config=(await state.ReadConfiguration(token)).Settings;var catalog=config.Payments??new();var wallet=await repository.WalletAsync(ActorKey(actor),token);
  return new(catalog.Currency,(catalog.Packages??[]).Where(x=>x.Enabled).ToArray(),config.Providers.Where(p=>p.Enabled&&p.Id is "dummy" or "paypal" or "stripe").Select(p=>new PaymentMethodInfo(p.Id,p.Name,p.Id=="dummy"||p.Environment!="live")).ToArray(),wallet.Wallet,wallet.Ledger,wallet.Orders.Select(Info).ToArray());
 }
 public Task<(WalletInfo Wallet,LedgerLine[] Ledger,PortalPaymentRow[] Orders)> WalletAsync(PortalActor actor,CancellationToken token)=>repository.WalletAsync(ActorKey(actor),token);
 public async Task<PaymentOrderInfo> StartAsync(PortalActor actor,StartPaymentRequest request,CancellationToken token)
 {
  NativeAdminCommands.RequestKey(request.RequestId);
  if(request.ProviderId is not ("dummy" or "paypal" or "stripe")||request.PackageId?.Length>32||request.Shards?.Length>60)throw new DemoException("Érvénytelen fizetési kérés.");
  var doc=await state.ReadConfiguration(token);
  if(await repository.FindRequestAsync(ActorKey(actor),request.RequestId,token) is {} prior){if(prior.RequestHash!=Hash(JsonSerializer.Serialize(request)))throw new DemoException("Azonos kérésazonosítóhoz eltérő tartalom tartozik.",409);return await ContinueAsync(prior,doc,token);}
  var config=doc.Settings;var provider=config.Providers.FirstOrDefault(p=>p.Id==request.ProviderId&&p.Enabled)??throw new DemoException("A fizetési mód nem érhető el.",409);
  var catalog=config.Payments??new();ShardPackage? package=null;string shards;long amount=0;
  if(provider.Id=="dummy"){if(request.PackageId is not null)throw new DemoException("A Dummy feltöltéshez csak SHARD-mennyiség szükséges.");shards=PaymentRules.Shards(request.Shards);}
  else{if(request.Shards is not null)throw new DemoException("A csomag SHARD-mennyiségét a szerver határozza meg.");package=(catalog.Packages??[]).FirstOrDefault(p=>p.Id==request.PackageId&&p.Enabled)??throw new DemoException("A SHARD-csomag nem érhető el.",409);shards=PaymentRules.Shards(package.Shards);amount=PaymentRules.Minor(package.Amount,catalog.Currency);}
  var at=time.GetUtcNow().UtcTicks;
  var candidate=new PortalPaymentRow{Id=Guid.NewGuid().ToString("N"),ActorKey=ActorKey(actor),RequestId=request.RequestId,RequestHash=Hash(JsonSerializer.Serialize(request)),ProviderId=provider.Id,Environment=provider.Environment,ClientId=provider.ClientId,PackageId=package?.Id??"",Name=package?.Name??"Dummy SHARD-feltöltés",Shards=shards,AmountMinor=amount,Currency=catalog.Currency,CreatedTicks=at,UpdatedTicks=at};
  if(provider.Id=="stripe")PaymentRules.StripeMinor(amount,catalog.Currency);
  var order=await repository.ReserveAsync(candidate,token);
  return await ContinueAsync(order,doc,token);
 }
 private async Task<PaymentOrderInfo> ContinueAsync(PortalPaymentRow order,NativePortalDocument doc,CancellationToken token)
 {
  if(order.Status is "completed" or "review")return Info(order);
  var at=time.GetUtcNow().UtcTicks;
  if(order.ProviderId=="dummy")
  {
   if(order.ExternalId is null)await repository.BindAsync(order.Id,new("dummy-"+order.Id,null),at,token);await repository.ApplyAsync(order.Id,new("dummy-"+order.Id,"dummy-"+order.Id,0,order.Currency),"dummy-"+order.Id,order.RequestHash,at,token);
  }
  else
  {
   if(order.ExternalId is not null)return Info(order);
   var gateway=gateways.Create(Connection(doc,order.ProviderId,order.Environment,order.ClientId));var checkout=await gateway.CreateAsync(order,options.BaseUri(),token);
   if(string.IsNullOrEmpty(checkout.Id)||checkout.Id.Length>128)throw new DemoException("A provider válasza nem érvényes.",503);
   await repository.BindAsync(order.Id,checkout,at,token);
  }
  return Info((await repository.FindAsync(order.Id,token))!);
 }
 public async Task<PaymentOrderInfo> RefreshAsync(PortalActor actor,string id,CancellationToken token)
 {
  var order=await Owned(actor,id,token);if(order.Status=="review")return Info(order);
  var doc=await state.ReadConfiguration(token);if(order.ProviderId=="dummy"||order.ExternalId is null)return await ContinueAsync(order,doc,token);var gateway=gateways.Create(Connection(doc,order.ProviderId,order.Environment,order.ClientId));var proof=await gateway.InspectAsync(order,true,token);
  if(proof is not null)await repository.ApplyAsync(order.Id,proof,"inspect-"+proof.TransactionId+"-"+proof.Kind,Hash(JsonSerializer.Serialize(proof)),time.GetUtcNow().UtcTicks,token);
  return Info((await repository.FindAsync(order.Id,token))!);
 }
 public async Task<PaymentWebhookResult> WebhookAsync(string providerId,string body,IReadOnlyDictionary<string,string> headers,CancellationToken token)
 {
  if(providerId is not ("paypal" or "stripe")||body is null||Encoding.UTF8.GetByteCount(body)>262144||headers.Count>8||headers.Any(h=>h.Key.Length>80||h.Value.Length>8192))throw new DemoException("Érvénytelen webhook.");
  var required=providerId=="stripe"?new[]{"Stripe-Signature"}:new[]{"PAYPAL-AUTH-ALGO","PAYPAL-CERT-URL","PAYPAL-TRANSMISSION-ID","PAYPAL-TRANSMISSION-SIG","PAYPAL-TRANSMISSION-TIME"};
  if(required.Any(h=>!headers.TryGetValue(h,out var value)||string.IsNullOrWhiteSpace(value)))throw new DemoException("A webhook aláírása vagy tartalma nem érvényes.",400);
  var doc=await state.ReadConfiguration(token);var provider=doc.Settings.Providers.First(p=>p.Id==providerId);var gateway=gateways.Create(Connection(doc,providerId,provider.Environment,provider.ClientId));
  var verified=await gateway.VerifyWebhookAsync(body,headers,token);if(verified is null)return new(true);
  if(string.IsNullOrEmpty(verified.Id)||verified.Id.Length>128||string.IsNullOrEmpty(verified.ExternalId)||verified.ExternalId.Length>128)throw new DemoException("Érvénytelen webhook.");
  var order=await repository.FindExternalAsync(providerId,provider.Environment,verified.ExternalId,token);if(order is null)return new(true);
  var proof=await gateway.InspectAsync(order,verified.Proof.Kind=="approved",token);if(proof is null)throw new DemoException("A fizetési eredmény még nem ellenőrizhető.",503);
  if(verified.Proof.Kind=="review")proof=proof with{Kind="review"};
  var duplicate=await repository.ApplyAsync(order.Id,proof,verified.Id,Hash(body),time.GetUtcNow().UtcTicks,token);return new(true,duplicate);
 }
 private async Task<PortalPaymentRow> Owned(PortalActor actor,string id,CancellationToken token)
 {if(!Guid.TryParseExact(id,"N",out _))throw new DemoException("A fizetés nem található.",404);var order=await repository.FindAsync(id,token);if(order?.ActorKey!=ActorKey(actor))throw new DemoException("A fizetés nem található.",404);return order;}
 private PaymentConnection Connection(NativePortalDocument doc,string id,string environment,string clientId)
 {
  var provider=doc.Settings.Providers.First(p=>p.Id==id);
  if(provider.ClientId!=clientId||provider.Environment!=environment||!doc.Secrets.TryGetValue("provider:"+id,out var secret)||id=="paypal"&&string.IsNullOrEmpty(clientId))throw new DemoException("A provider hitelesítése még nincs beállítva.",503);
  var webhook=doc.Secrets.TryGetValue("webhook:"+id,out var value)?state.Unprotect(value):"";
  return new(id,environment,clientId,state.Unprotect(secret),provider.WebhookId,webhook);
 }
 private static string Hash(string value)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
 public static PaymentOrderInfo Info(PortalPaymentRow order)=>new(order.Id,order.ProviderId,order.Name,order.Shards,PaymentRules.Major(order.AmountMinor,order.Currency),order.Currency,order.Status,order.ProviderId=="dummy"||order.Environment!="live",new(order.CreatedTicks,TimeSpan.Zero),order.Status=="pending"?order.CheckoutUrl:null);
}
