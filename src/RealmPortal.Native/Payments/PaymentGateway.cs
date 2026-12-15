using RealmPortal.Contracts;
using RealmPortal.Native.Persistence;
namespace RealmPortal.Native.Payments;

public sealed class PaymentOptions
{
 public string PublicBaseUrl{get;set;}="";
 public Uri BaseUri(){if(!Uri.TryCreate(PublicBaseUrl,UriKind.Absolute,out var uri)||uri.Scheme is not ("http" or "https")||uri.Scheme=="http"&&!uri.IsLoopback||uri.UserInfo.Length!=0||uri.Query.Length!=0||uri.Fragment.Length!=0||uri.AbsolutePath!="/")throw new DemoException("A fizetési visszatérési cím még nincs beállítva.",503);return uri;}
}
public sealed record PaymentConnection(string ProviderId,string Environment,string ClientId,string Secret,string WebhookId,string WebhookSecret);
public sealed record ProviderCheckout(string Id,string? Url);
public sealed record PaymentProof(string ExternalId,string TransactionId,long AmountMinor,string Currency,string Kind="paid");
public sealed record VerifiedPaymentEvent(string Id,string ExternalId,PaymentProof Proof);
public interface IPaymentGateway
{
 Task<ProviderCheckout> CreateAsync(PortalPaymentRow order,Uri returnBase,CancellationToken token);
 Task<PaymentProof?> InspectAsync(PortalPaymentRow order,bool capture,CancellationToken token);
 Task<VerifiedPaymentEvent?> VerifyWebhookAsync(string body,IReadOnlyDictionary<string,string> headers,CancellationToken token);
}
public interface IPaymentGatewayFactory{IPaymentGateway Create(PaymentConnection connection);}
public interface IPaymentRepository
{
 Task<PortalPaymentRow> ReserveAsync(PortalPaymentRow candidate,CancellationToken token);
 Task<PortalPaymentRow?> FindRequestAsync(string actorKey,string requestId,CancellationToken token);
 Task<PortalPaymentRow?> FindAsync(string id,CancellationToken token);
 Task<PortalPaymentRow?> FindExternalAsync(string provider,string environment,string externalId,CancellationToken token);
 Task BindAsync(string id,ProviderCheckout checkout,long at,CancellationToken token);
 Task<bool> ApplyAsync(string id,PaymentProof proof,string eventId,string hash,long at,CancellationToken token);
 Task<(WalletInfo Wallet,LedgerLine[] Ledger,PortalPaymentRow[] Orders)> WalletAsync(string actorKey,CancellationToken token);
}
