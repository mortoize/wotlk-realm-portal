using System.Security.Cryptography;
using System.Text.Json;
using RealmPortal.Native.Persistence;

namespace RealmPortal.Native.Security;

public sealed class InstallationValues
{
    public NativeOptions? Native {get;set;}
    public PortalDataOptions? Data {get;set;}
    public string PublicBaseUrl {get;set;}="";
    public bool Complete {get;set;}
    public string OwnerHash {get;set;}="";
    public DateTimeOffset OwnerExpires {get;set;}
}
/// <summary>Private persistent installation configuration; database secrets never enter the Web response.</summary>
public sealed class InstallationSettings
{
    private readonly string directory;private readonly string file;private readonly SecurityProtector protector;private readonly object gate=new();
    public SecurityProtector Protector=>protector;
    public InstallationSettings(string directory)
    {
        this.directory=Path.GetFullPath(directory);Directory.CreateDirectory(this.directory);Private(this.directory,true);
        var keyFile=Path.Combine(this.directory,"security.key");
        if(!File.Exists(keyFile)&&File.Exists(Path.Combine(this.directory,"installation.enc")))throw new InvalidOperationException("The installation encryption key is missing. Restore security.key from the matching backup; do not generate a replacement.");
        if(!File.Exists(keyFile)){try{using var f=new FileStream(keyFile,FileMode.CreateNew,FileAccess.Write,FileShare.None);f.Write(RandomNumberGenerator.GetBytes(32));Private(keyFile);}catch(IOException)when(File.Exists(keyFile)) {}}
        protector=new(File.ReadAllBytes(keyFile));file=Path.Combine(this.directory,"installation.enc");
    }
    public InstallationValues Read(){lock(gate)return File.Exists(file)?JsonSerializer.Deserialize<InstallationValues>(protector.Unprotect(File.ReadAllText(file)))??throw new InvalidOperationException("Invalid installation configuration."):new();}
    public void Update(Action<InstallationValues> change)
    {lock(gate){var value=Read();change(value);var temporary=file+"."+Guid.NewGuid().ToString("N");File.WriteAllText(temporary,protector.Protect(JsonSerializer.Serialize(value)));Private(temporary);File.Move(temporary,file,true);}}
    public string IssueOwnerToken(DateTimeOffset now)
    {
        lock(gate)
        {
            var value=Read();if(value.Complete)throw new InvalidOperationException("Installation is complete. Use the explicit operator recovery command.");
            var tokenFile=Path.Combine(directory,"setup.token");
            if(value.OwnerExpires>now&&File.Exists(tokenFile)){var previous=File.ReadAllText(tokenFile).Trim();if(SecurityProtector.Equal(value.OwnerHash,SecurityProtector.Hash(previous)))return previous;}
            var token=SecurityProtector.RandomToken();File.WriteAllText(tokenFile,token);Private(tokenFile);Update(v=>{v.OwnerHash=SecurityProtector.Hash(token);v.OwnerExpires=now.AddHours(24);});return token;
        }
    }
    public bool Authorize(string token,DateTimeOffset now)
    {if(token.Length!=64)return false;var value=Read();return !value.Complete&&value.OwnerExpires>now&&SecurityProtector.Equal(value.OwnerHash,SecurityProtector.Hash(token));}
    public void Complete()=>Update(v=>{v.Complete=true;v.OwnerHash="";v.OwnerExpires=DateTimeOffset.MinValue;});
    private static void Private(string path,bool directory=false){if(!OperatingSystem.IsWindows())File.SetUnixFileMode(path,UnixFileMode.UserRead|UnixFileMode.UserWrite|(directory?UnixFileMode.UserExecute:0));}
}
