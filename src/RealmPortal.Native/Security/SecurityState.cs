using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RealmPortal.Contracts;
using RealmPortal.Native.Persistence;

namespace RealmPortal.Native.Security;

public sealed class SecurityDocumentRow
{
    public string Id {get;set;}="";
    public long Revision {get;set;}
    public string Ciphertext {get;set;}="";
}
public sealed class SecurityDocument
{
    public long Revision {get;set;}
    public MailSettings Mail {get;set;}=new(Policy:new());
    public string MailSecret {get;set;}="";
    public string RefreshToken {get;set;}="";
    public Dictionary<string,FactorState> Factors {get;set;}=new();
    public Dictionary<string,SecurityChallenge> Challenges {get;set;}=new();
    public List<SecurityMail> Outbox {get;set;}=[];
    public List<SecurityAudit> Audit {get;set;}=[];
    public Dictionary<string,SecurityThrottle> Throttles {get;set;}=new();
    public bool SetupComplete {get;set;}
    public string SetupAdminId {get;set;}="";
    public string SetupAdminFingerprint {get;set;}="";
}
public sealed class FactorState
{
    public string Fingerprint {get;set;}="";
    public long LastStep {get;set;}=-1;
    public List<string> RecoveryHashes {get;set;}=[];
    public string VerifiedEmail {get;set;}="";
    public string Language {get;set;}="hu";
}
public sealed class SecurityChallenge
{
    public string Id {get;set;}="";
    public string Kind {get;set;}="";
    public string ActorKey {get;set;}="";
    public string Fingerprint {get;set;}="";
    public string Payload {get;set;}="";
    public DateTimeOffset ExpiresAt {get;set;}
    public int Attempts {get;set;}
}
public sealed class SecurityMail
{
    public string Id {get;set;}="";
    public string Kind {get;set;}="";
    public string Recipient {get;set;}="";
    public string Subject {get;set;}="";
    public string Text {get;set;}="";
    public MailSettings Profile {get;set;}=new();
    public string Secret {get;set;}="";
    public string RefreshToken {get;set;}="";
    public string Status {get;set;}="queued";
    public int Attempts {get;set;}
    public DateTimeOffset CreatedAt {get;set;}
    public DateTimeOffset ExpiresAt {get;set;}
    public DateTimeOffset AvailableAt {get;set;}
    public DateTimeOffset LeaseUntil {get;set;}
    public string Lease {get;set;}="";
    public string Error {get;set;}="";
}
public sealed record SecurityAudit(string Actor, string Action, string Result, DateTimeOffset At)
{public string Id {get;init;}=Guid.NewGuid().ToString("N");}
public sealed class SecurityThrottle { public DateTimeOffset Until {get;set;} public int Count {get;set;} }

public sealed class SecurityProtector
{
    private readonly byte[] key;
    public SecurityProtector(byte[] key) {if(key.Length!=32)throw new ArgumentException("A 256-bit security key is required.");this.key=key.ToArray();}
    public string Protect(string value)
    {
        var plain=Encoding.UTF8.GetBytes(value);var nonce=RandomNumberGenerator.GetBytes(12);var cipher=new byte[plain.Length];var tag=new byte[16];
        try {using var aes=new AesGcm(key,16);aes.Encrypt(nonce,plain,cipher,tag,"RealmPortal.Security.v1"u8);return Convert.ToBase64String(nonce.Concat(tag).Concat(cipher).ToArray());}
        finally {CryptographicOperations.ZeroMemory(plain);}
    }
    public string Unprotect(string value)
    {
        var bytes=Convert.FromBase64String(value);if(bytes.Length<28)throw new CryptographicException("Invalid security envelope.");var plain=new byte[bytes.Length-28];
        try {using var aes=new AesGcm(key,16);aes.Decrypt(bytes.AsSpan(0,12),bytes.AsSpan(28),bytes.AsSpan(12,16),plain,"RealmPortal.Security.v1"u8);return Encoding.UTF8.GetString(plain);}
        finally {CryptographicOperations.ZeroMemory(plain);}
    }
    public static string RandomToken()=>Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    public static string Hash(string value)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    public static bool Equal(string left,string right)=>CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(left),Encoding.UTF8.GetBytes(right));
}

public interface ISecurityStore
{
    Task<SecurityDocument> ReadAsync(CancellationToken token=default);
    Task<T> UpdateAsync<T>(Func<SecurityDocument,T> change,CancellationToken token=default);
}

/// <summary>One encrypted EF aggregate keeps proof consumption and outbox insertion atomic across replicas.</summary>
public sealed class MySqlSecurityStore(Func<PortalDataOptions> options,SecurityProtector protector) : ISecurityStore
{
    private PortalDbContext Context() {var o=options();return new(new DbContextOptionsBuilder<PortalDbContext>().UseMySql(o.ConnectionString,new MySqlServerVersion(Version.Parse(o.ServerVersion))).Options);}
    public async Task<SecurityDocument> ReadAsync(CancellationToken token=default)
    {await using var db=Context();var row=await db.SecurityDocuments.AsNoTracking().SingleOrDefaultAsync(x=>x.Id=="security-v1",token);return row is null?new():JsonSerializer.Deserialize<SecurityDocument>(protector.Unprotect(row.Ciphertext))??throw new InvalidOperationException("Invalid security document.");}
    public async Task<T> UpdateAsync<T>(Func<SecurityDocument,T> change,CancellationToken token=default)
    {
        for(var attempt=0;attempt<12;attempt++)
        {
            await using var db=Context();var row=await db.SecurityDocuments.SingleOrDefaultAsync(x=>x.Id=="security-v1",token);
            var value=row is null?new SecurityDocument():JsonSerializer.Deserialize<SecurityDocument>(protector.Unprotect(row.Ciphertext))!;
            var previousAudit=value.Audit.Select(x=>x.Id).ToHashSet(StringComparer.Ordinal);
            var result=change(value);value.Revision++;var envelope=protector.Protect(JsonSerializer.Serialize(value));
            foreach(var entry in value.Audit.Where(x=>!previousAudit.Contains(x.Id)))db.Audit.Add(new(){RealmId="",Actor=entry.Actor,Action=entry.Action,Result=entry.Result,AtTicks=entry.At.UtcTicks});
            if(row is null)db.SecurityDocuments.Add(new(){Id="security-v1",Revision=value.Revision,Ciphertext=envelope});else{row.Revision=value.Revision;row.Ciphertext=envelope;}
            try {await db.SaveChangesAsync(token);return result;}
            catch(DbUpdateConcurrencyException)when(attempt<11){}
            catch(DbUpdateException e)when(e.InnerException is MySqlConnector.MySqlException{Number:1062}&&attempt<11){}
        }
        throw new DemoException("A beállítás időközben változott. Próbáld újra.",409);
    }
}
public sealed class MemorySecurityStore : ISecurityStore
{
    private SecurityDocument document=new();private readonly object gate=new();
    public Task<SecurityDocument> ReadAsync(CancellationToken token=default){token.ThrowIfCancellationRequested();lock(gate)return Task.FromResult(Clone(document));}
    public Task<T> UpdateAsync<T>(Func<SecurityDocument,T> change,CancellationToken token=default){token.ThrowIfCancellationRequested();lock(gate){var next=Clone(document);var result=change(next);next.Revision++;document=next;return Task.FromResult(result);}}
    private static SecurityDocument Clone(SecurityDocument value)=>JsonSerializer.Deserialize<SecurityDocument>(JsonSerializer.Serialize(value))!;
}
