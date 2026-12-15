using System.Security.Cryptography;
using RealmPortal.Contracts;
namespace RealmPortal.Native.Security;

/// <summary>Explicit Dummy adapter and deterministic unit-test seam, never a native fallback.</summary>
public sealed class MemoryGameSecurityStore(string domain="family-auth") : IGameSecurityStore
{
    private readonly Dictionary<uint,GameSecurityAccount> values=new();private readonly object gate=new();
    public string MasterKey {get;set;}="";
    public bool FactorConfigurationValid {get;set;}=true;
    public Task<bool> IsFactorConfigurationValidAsync(CancellationToken token=default){token.ThrowIfCancellationRequested();return Task.FromResult(FactorConfigurationValid);}
    public void Seed(uint id,string name,string password,bool admin=false,string email="",byte[]? factor=null,bool technical=false)
    {var salt=RandomNumberGenerator.GetBytes(32);lock(gate)values[id]=new(domain,id,name,salt,WotlkCredentials.Verifier(name,password,salt),factor,email,admin?3:0,admin,Technical:technical);}
    public Task<GameSecurityAccount?> FindAsync(string name,CancellationToken token=default){token.ThrowIfCancellationRequested();lock(gate)return Task.FromResult(values.Values.FirstOrDefault(x=>string.Equals(x.Name,name,StringComparison.OrdinalIgnoreCase)));}
    public Task<GameSecurityAccount?> FindIdAsync(string id,CancellationToken token=default){token.ThrowIfCancellationRequested();lock(gate)return Task.FromResult(uint.TryParse(id,out var n)?values.GetValueOrDefault(n):null);}
    public Task<bool> HasHumanAdminAsync(CancellationToken token=default){token.ThrowIfCancellationRequested();lock(gate)return Task.FromResult(values.Values.Any(x=>x.GlobalAdmin&&!x.Technical));}
    private Task<bool> Replace(GameSecurityAccount original,Func<GameSecurityAccount,GameSecurityAccount> change){lock(gate){if(!values.TryGetValue(original.Id,out var current)||current.CredentialFingerprint!=original.CredentialFingerprint)return Task.FromResult(false);values[current.Id]=change(current);return Task.FromResult(true);}}
    public Task<bool> ReplaceFactorAsync(GameSecurityAccount a,byte[]? replacement,CancellationToken token=default)=>Replace(a,x=>x with{Totp=replacement});
    public Task<bool> ChangeEmailAsync(GameSecurityAccount a,string email,CancellationToken token=default)=>Replace(a,x=>x with{Email=email});
    public Task<bool> ChangePasswordAsync(GameSecurityAccount a,byte[] salt,byte[] verifier,CancellationToken token=default)=>Replace(a,x=>x with{Salt=salt,Verifier=verifier});
    public Task<GameSecurityAccount> CreateAsync(string name,byte[] salt,byte[] verifier,string email,byte[]? factor,bool admin,string bootstrapConnection="",CancellationToken token=default)
    {token.ThrowIfCancellationRequested();lock(gate){if(values.Values.Any(x=>x.Name==name)||admin&&values.Values.Any(x=>x.GlobalAdmin&&!x.Technical))throw new DemoException("Az account vagy admin már létezik.",409);var id=values.Keys.DefaultIfEmpty(0u).Max()+1;var a=new GameSecurityAccount(domain,id,name,salt,verifier,factor,email,admin?3:0,admin);values[id]=a;return Task.FromResult(a);}}
}
