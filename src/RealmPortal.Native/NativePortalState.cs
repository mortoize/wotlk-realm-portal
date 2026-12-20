using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using RealmPortal.Contracts;
namespace RealmPortal.Native;

public sealed class NativePortalDocument
{
    public int SchemaVersion { get; set; } = 1;
    public AdminSettings Settings { get; set; } = null!;
    public Dictionary<string,string> Secrets { get; set; } = new();
    public Dictionary<string,NativeReceipt> Receipts { get; set; } = new();
    public List<NativeAudit> Audit { get; set; } = [];
}
public sealed record NativeAudit(string RealmId,AuditLine Line);
public sealed record NativeReceipt(string ActorId,string RequestId,string Hash,string RealmId,string? CharacterId,string Action,string Reason,string Status,string Message,DateTimeOffset At,string? NativeJobId=null,string? Context=null);

/// <summary>Portal persistence boundary and secret protection; the configured store owns durability.</summary>
public sealed class NativePortalState
{
    private readonly RealmPortal.Native.Persistence.IPortalDocumentStore store;
    private readonly byte[]? key;
    public NativePortalState(NativeOptions options, RealmPortal.Native.Persistence.IPortalDocumentStore? store = null)
    {
        this.store = store ?? new RealmPortal.Native.Persistence.JsonPortalDocumentStore(options);
        key = string.IsNullOrEmpty(options.SecretsKey) ? null : Convert.FromHexString(options.SecretsKey);
    }
    public async Task<NativePortalDocument> Read(CancellationToken token = default) => Normalize(await store.ReadAsync(false, token));
    public async Task<NativePortalDocument> ReadConfiguration(CancellationToken token = default) => Normalize(await store.ReadAsync(true, token));
    private static NativePortalDocument Normalize(NativePortalDocument value) { value.Settings=value.Settings with { Prices=ServicePricing.Complete(value.Settings.Prices), Services=ServicePricing.CompleteServices(value.Settings.Services) }; return value; }
    public Task Update(Action<NativePortalDocument> change, CancellationToken token = default) => store.UpdateAsync(change, token);
    public async Task<OperationLogPage> QueryLog(OperationLogQuery query,string[] realms,bool global,CancellationToken token,RealmPortal.Native.Persistence.OperationLogSelection? selection=null)
    {
        if(store is RealmPortal.Native.Persistence.IOperationLogStore logs)return await logs.QueryLogAsync(query,realms,global,token,selection);
        var doc=await store.ReadAsync(false,token);
        var entries=query.Kind=="operations"?doc.Receipts.Where(p=>p.Value.RealmId=="global"?global:realms.Contains(p.Value.RealmId)).Select(p=>new OperationLogEntry(p.Key,"operations",p.Value.RealmId,"Account "+p.Value.ActorId,p.Value.ActorId,p.Value.Action,p.Value.Status,p.Value.CharacterId,p.Value.Reason,p.Value.Message,p.Value.At,p.Value.RequestId,p.Value.NativeJobId)):
            doc.Audit.Select((p,i)=>(p,i)).Where(v=>v.p.RealmId=="global"?global:realms.Contains(v.p.RealmId)).Select(v=>new OperationLogEntry("audit:"+v.i,"audit",v.p.RealmId,v.p.Line.Actor,null,v.p.Line.Action,"recorded",null,v.p.Line.Reason,v.p.Line.Result,v.p.Line.At));
        entries=entries.Where(r=>(query.Realm=="all"||r.RealmId==query.Realm)&&(query.Status=="all"||r.Status==query.Status)&&(!query.From.HasValue||r.At>=query.From)&&(!query.To.HasValue||r.At<=query.To));
        if(query.Search.Trim().Length>0)entries=entries.Where(r=>string.Join(' ',r.Actor,r.Action,r.Reason,r.Result,r.RequestId,r.CharacterId).Contains(query.Search.Trim(),StringComparison.OrdinalIgnoreCase));
        if(selection is not null)entries=entries.Where(selection.Matches);
        var sorted=query.Descending?entries.OrderByDescending(r=>r.At).ThenByDescending(r=>r.Id,StringComparer.Ordinal):entries.OrderBy(r=>r.At).ThenBy(r=>r.Id,StringComparer.Ordinal);var total=sorted.Count();var pages=Math.Max(1,(total+query.PageSize-1)/query.PageSize);var page=Math.Min(query.Page,pages);
        return new(sorted.Skip((page-1)*query.PageSize).Take(query.PageSize).ToArray(),total,page,query.PageSize,pages);
    }
    internal static NativePortalDocument Defaults(NativeOptions o)=>new(){Settings=new(
        o.Realms.Select(r=>new RealmSettings(r.Id.ToString(),"",r.SoapHost.Length>0?r.SoapHost:r.Host,r.SoapPort,r.Enabled,r.SoapUsername,r.SoapPassword.Length>0)).ToArray(),
        new(){["ff"]="0",["rename"]="0",["customize"]="0",["dm"]="0",["pb"]="0",["recipeUnit"]="0",["professionBase"]="0"},
        new(){["ff"]=false,["recipes"]=false,["profession"]=false,["rename"]=false,["customize"]=false,["dm"]=false,["pb"]=false},
        new[]{("dummy","Dummy"),("paypal","PayPal"),("stripe","Stripe"),("mollie","Mollie"),("barion","Barion"),("simplepay","SimplePay"),("revolut","Revolut"),("viva","Viva.com"),("adyen","Adyen")}.Select(p=>new ProviderInfo(p.Item1,p.Item2,false,p.Item1=="dummy"?"Tesztelési mód":"Még nem elérhető")).ToArray(),
        false,"server-day","0",48,"dalaran","",1,o.PortalTitle,true)};
    public string Protect(string secret)
    {
        if(key is null||key.Length!=32)throw new InvalidOperationException("Portal secret protection is not configured.");
        var plain=Encoding.UTF8.GetBytes(secret);var nonce=RandomNumberGenerator.GetBytes(12);var cipher=new byte[plain.Length];var tag=new byte[16];
        try{using var aes=new AesGcm(key,16);aes.Encrypt(nonce,plain,cipher,tag);return Convert.ToBase64String(nonce.Concat(tag).Concat(cipher).ToArray());}
        finally{CryptographicOperations.ZeroMemory(plain);}
    }
    public string Unprotect(string packet)
    {
        if(key is null||key.Length!=32)throw new InvalidOperationException("Portal secret protection is not configured.");
        var data=Convert.FromBase64String(packet);if(data.Length<28)throw new CryptographicException("Invalid portal secret.");var plain=new byte[data.Length-28];
        try{using var aes=new AesGcm(key,16);aes.Decrypt(data.AsSpan(0,12),data.AsSpan(28),data.AsSpan(12,16),plain);return Encoding.UTF8.GetString(plain);}
        finally{CryptographicOperations.ZeroMemory(plain);}
    }
}
