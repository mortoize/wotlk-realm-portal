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
public sealed record NativeReceipt(string ActorId,string RequestId,string Hash,string RealmId,string? CharacterId,string Action,string Reason,string Status,string Message,DateTimeOffset At,string? NativeJobId=null);

/// <summary>Single Functions instance durable journal, atomically replaced on its private volume.</summary>
public sealed class NativePortalState
{
    private static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web){WriteIndented=true};
    private readonly SemaphoreSlim gate=new(1,1);
    private readonly string? path;
    private readonly byte[]? key;
    private NativePortalDocument document;
    public NativePortalState(NativeOptions options)
    {
        path=string.IsNullOrEmpty(options.StatePath)?null:Path.GetFullPath(options.StatePath);
        key=string.IsNullOrEmpty(options.SecretsKey)?null:Convert.FromHexString(options.SecretsKey);
        document=path is not null&&File.Exists(path)?JsonSerializer.Deserialize<NativePortalDocument>(File.ReadAllText(path),Json)??throw new InvalidDataException("Invalid portal state."):Defaults(options);
        if(document.SchemaVersion!=1)throw new InvalidDataException("Unsupported portal state schema.");
    }
    private static NativePortalDocument Defaults(NativeOptions o)=>new(){Settings=new(
        o.Realms.Select(r=>new RealmSettings(r.Id.ToString(),"",r.SoapHost.Length>0?r.SoapHost:r.Host,r.SoapPort,r.Enabled,r.SoapUsername,r.SoapPassword.Length>0)).ToArray(),
        new(){["ff"]="0",["rename"]="0",["customize"]="0",["dm"]="0",["pb"]="0",["recipeUnit"]="0",["professionBase"]="0"},
        new(){["ff"]=false,["recipes"]=false,["profession"]=false,["rename"]=false,["customize"]=false,["dm"]=false,["pb"]=false},
        new[]{("dummy","Dummy"),("paypal","PayPal"),("stripe","Stripe"),("mollie","Mollie"),("barion","Barion"),("simplepay","SimplePay"),("revolut","Revolut"),("viva","Viva.com"),("adyen","Adyen")}.Select(p=>new ProviderInfo(p.Item1,p.Item2,false,p.Item1=="dummy"?"Tesztelési mód":"Még nem elérhető")).ToArray(),
        false,"server-day","0",48,"dalaran","",1,o.PortalTitle,true)};
    private static NativePortalDocument Copy(NativePortalDocument value)=>JsonSerializer.Deserialize<NativePortalDocument>(JsonSerializer.SerializeToUtf8Bytes(value,Json),Json)!;
    public async Task<NativePortalDocument> Read(CancellationToken token=default)
    {await gate.WaitAsync(token);try{return Copy(document);}finally{gate.Release();}}
    public async Task Update(Action<NativePortalDocument> change,CancellationToken token=default)
    {
        if(path is null)throw new DemoException("Az adminisztráció nincs engedélyezve.",503);
        await gate.WaitAsync(token);
        try
        {
            var next=Copy(document);change(next);
            if(next.Receipts.Count>5000)throw new DemoException("A műveleti tárhely megtelt. Kérd az üzemeltető segítségét.",503);
            next.Audit=next.Audit.TakeLast(2000).ToList();
            var directory=Path.GetDirectoryName(path)!;Directory.CreateDirectory(directory);
            var temporary=path+".pending";await File.WriteAllBytesAsync(temporary,JsonSerializer.SerializeToUtf8Bytes(next,Json),token);
            if(!OperatingSystem.IsWindows())File.SetUnixFileMode(temporary,UnixFileMode.UserRead|UnixFileMode.UserWrite);
            File.Move(temporary,path,true);document=next;
        }
        finally{gate.Release();}
    }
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
