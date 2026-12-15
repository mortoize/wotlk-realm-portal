using RealmPortal.Contracts;
using RealmPortal.Native.Payments;
namespace RealmPortal.Native;

public sealed partial class NativeBackend:IPortalPayments
{
 private PortalPayments Payments=>paymentService??throw new DemoException("A fizetési adattár még nincs beállítva.",503);
 public async Task<PaymentCatalog> GetPaymentsAsync(PortalActor actor,CancellationToken token=default)=>await Payments.CatalogAsync(await GetSessionAsync(actor,token),token);
 public async Task<PaymentOrderInfo> StartPaymentAsync(PortalActor actor,StartPaymentRequest request,CancellationToken token=default)=>await Payments.StartAsync(await GetSessionAsync(actor,token),request,token);
 public async Task<PaymentOrderInfo> RefreshPaymentAsync(PortalActor actor,string id,CancellationToken token=default)=>await Payments.RefreshAsync(await GetSessionAsync(actor,token),id,token);
 public Task<PaymentWebhookResult> ReceivePaymentWebhookAsync(string provider,string body,IReadOnlyDictionary<string,string> headers,CancellationToken token=default)=>Payments.WebhookAsync(provider,body,headers,token);
}
