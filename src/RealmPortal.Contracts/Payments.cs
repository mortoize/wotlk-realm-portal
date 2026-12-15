using System.Globalization;
using System.Numerics;

namespace RealmPortal.Contracts;

/// <summary>Administrator-owned catalog; amount is a decimal major-unit string, never a float.</summary>
public sealed record PaymentCatalogSettings(string Currency="EUR", ShardPackage[]? Packages=null);
public sealed record ShardPackage(string Id,string Name,string Shards,string Amount,bool Enabled=false);
public sealed record PaymentMethodInfo(string Id,string Name,bool IsTest);
public sealed record PaymentCatalog(string Currency,ShardPackage[] Packages,PaymentMethodInfo[] Methods,WalletInfo Wallet,LedgerLine[] Ledger,PaymentOrderInfo[] Orders);
/// <summary>No client-supplied price, currency, account or return URL is accepted.</summary>
public sealed record StartPaymentRequest(string RequestId,string ProviderId,string? PackageId=null,string? Shards=null);
public sealed record PaymentOrderInfo(string Id,string ProviderId,string Name,string Shards,string Amount,string Currency,string Status,bool IsTest,DateTimeOffset CreatedAt,string? CheckoutUrl=null);
public sealed record PaymentWebhookEnvelope(string Body,Dictionary<string,string> Headers);
public sealed record PaymentWebhookResult(bool Accepted,bool Duplicate=false);
public interface IPortalPayments
{
    Task<PaymentCatalog> GetPaymentsAsync(PortalActor actor,CancellationToken token=default);
    Task<PaymentOrderInfo> StartPaymentAsync(PortalActor actor,StartPaymentRequest request,CancellationToken token=default);
    Task<PaymentOrderInfo> RefreshPaymentAsync(PortalActor actor,string id,CancellationToken token=default);
    Task<PaymentWebhookResult> ReceivePaymentWebhookAsync(string provider,string body,IReadOnlyDictionary<string,string> headers,CancellationToken token=default);
}

public static class PaymentRules
{
    public static readonly string[] Currencies=["EUR","HUF","USD"];
    public static int Scale(string currency)=>currency=="HUF"?0:2;
    public static long Minor(string amount,string currency,bool allowZero=false)
    {
        if(!Currencies.Contains(currency)||string.IsNullOrEmpty(amount)||amount.Length>20)throw new DemoException("Érvénytelen fizetési összeg vagy pénznem.");
        var parts=amount.Split('.');var scale=Scale(currency);
        if(parts.Length>2||parts.Any(p=>p.Length==0||p.Any(c=>c is <'0' or >'9'))||parts.Length==2&&(scale==0||parts[1].Length>scale))throw new DemoException("Érvénytelen fizetési összeg vagy pénznem.");
        if(!long.TryParse(parts[0],NumberStyles.None,CultureInfo.InvariantCulture,out var major)||major>99999999)throw new DemoException("Érvénytelen fizetési összeg vagy pénznem.");
        var result=checked(major*(scale==0?1:100)+(parts.Length==2?int.Parse(parts[1].PadRight(2,'0'),CultureInfo.InvariantCulture):0));
        if(result>99999999||result<0||!allowZero&&result==0)throw new DemoException("Pozitív, támogatott fizetési összeg szükséges.");
        return result;
    }
    public static string Major(long minor,string currency)=>Scale(currency)==0?minor.ToString(CultureInfo.InvariantCulture):(minor/100m).ToString("0.00",CultureInfo.InvariantCulture);
    public static long StripeMinor(long minor,string currency){var amount=checked(currency=="HUF"?minor*100:minor);if(amount is <0 or >99999999)throw new DemoException("Érvénytelen fizetési összeg vagy pénznem.");return amount;}
    public static string Shards(string? value)
    {
        var result=ServicePricing.Amount(value);
        if(BigInteger.Parse(result,CultureInfo.InvariantCulture)<=0)throw new DemoException("Pozitív egész SHARD-mennyiséget adj meg.");
        return result;
    }
    public static void Validate(PaymentCatalogSettings? settings)
    {
        var value=settings??new();var packages=value.Packages??[];
        if(!Currencies.Contains(value.Currency)||packages.Length>40||packages.Any(p=>p is null)||packages.Select(p=>p.Id).Distinct(StringComparer.Ordinal).Count()!=packages.Length)throw new DemoException("Érvénytelen fizetési katalógus.");
        foreach(var p in packages)
        {
            if(string.IsNullOrWhiteSpace(p.Id)||p.Id.Length>32||p.Id.Any(c=>!char.IsAsciiLetterOrDigit(c)&&c is not '-' and not '_')||string.IsNullOrWhiteSpace(p.Name)||p.Name.Length>100||p.Name.Any(char.IsControl))throw new DemoException("Érvénytelen SHARD-csomag.");
            Shards(p.Shards);Minor(p.Amount,value.Currency,!p.Enabled);
        }
    }
}
