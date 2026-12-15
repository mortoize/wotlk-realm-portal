using System.Security.Cryptography;
using System.Text;
using MySqlConnector;
using RealmPortal.Contracts;

namespace RealmPortal.Native.Security;

public sealed record GameSecurityAccount(string Domain,uint Id,string Name,byte[] Salt,byte[] Verifier,byte[]? Totp,string Email,int GmLevel,bool GlobalAdmin,bool Blocked=false,bool Technical=false)
{
    public string Key=>Domain+":"+Id;
    public string FactorFingerprint=>Totp is null?"":Convert.ToHexString(SHA256.HashData(Totp));
    public string CredentialFingerprint=>Convert.ToHexString(SHA256.HashData(Salt.Concat(Verifier).Concat(Totp??[]).ToArray()));
    public bool PasswordMatches(string password)=>!Blocked&&!Technical&&WotlkCredentials.Verify(Name,password,Salt,Verifier);
}
public interface IGameSecurityStore
{
    string MasterKey {get;}
    Task<bool> IsFactorConfigurationValidAsync(CancellationToken token=default);
    Task<GameSecurityAccount?> FindAsync(string account,CancellationToken token=default);
    Task<GameSecurityAccount?> FindIdAsync(string id,CancellationToken token=default);
    Task<bool> HasHumanAdminAsync(CancellationToken token=default);
    Task<bool> ReplaceFactorAsync(GameSecurityAccount account,byte[]? replacement,CancellationToken token=default);
    Task<bool> ChangeEmailAsync(GameSecurityAccount account,string email,CancellationToken token=default);
    Task<bool> ChangePasswordAsync(GameSecurityAccount account,byte[] salt,byte[] verifier,CancellationToken token=default);
    Task<GameSecurityAccount> CreateAsync(string name,byte[] salt,byte[] verifier,string email,byte[]? factor,bool admin,string bootstrapConnection="",CancellationToken token=default);
}

public sealed class MySqlGameSecurityStore(Func<NativeOptions> options,Func<string[]> technicalAccounts) : IGameSecurityStore
{
    private readonly object masterGate=new();private string checkedMaster="";private bool masterValid;
    public string MasterKey=>options().TotpMasterSecret;
    public async Task<bool> IsFactorConfigurationValidAsync(CancellationToken token=default)
    {
        await using var c=await Open(null,token);await using var query=new MySqlCommand($"SELECT digest FROM {Auth}.secret_digest WHERE id=0",c);var digest=await query.ExecuteScalarAsync(token) as string;var master=MasterKey;var identity=SecurityProtector.Hash((digest??"")+":"+master);
        lock(masterGate){if(identity!=checkedMaster){masterValid=NativeTotp.MasterMatches(digest,master);checkedMaster=identity;}return masterValid;}
    }
    private async Task<MySqlConnection> Open(string? connection,CancellationToken token){var c=new MySqlConnection(connection??options().ConnectionString);try{await c.OpenAsync(token);return c;}catch{await c.DisposeAsync();throw;}}
    private string Auth=>NativeOptions.Identifier(options().AuthDatabase);
    private bool Technical(string name)=>technicalAccounts().Concat(options().Realms.Select(x=>x.SoapUsername)).Any(x=>string.Equals(x,name,StringComparison.OrdinalIgnoreCase));
    public Task<GameSecurityAccount?> FindAsync(string account,CancellationToken token=default)=>Find("a.username",WotlkCredentials.AccountName(account),token);
    public Task<GameSecurityAccount?> FindIdAsync(string id,CancellationToken token=default)=>uint.TryParse(id,out var n)?Find("a.id",n,token):Task.FromResult<GameSecurityAccount?>(null);
    private async Task<GameSecurityAccount?> Find(string field,object value,CancellationToken token)
    {
        await using var c=await Open(null,token);await using var cmd=new MySqlCommand($"SELECT a.id,a.username,a.salt,a.verifier,a.totp_secret,a.email,COALESCE((SELECT MAX(gmlevel) FROM {Auth}.account_access aa WHERE aa.id=a.id),0) gm,EXISTS(SELECT 1 FROM {Auth}.account_access aa WHERE aa.id=a.id AND aa.RealmID=-1 AND aa.gmlevel>=@minimum) globalgm,EXISTS(SELECT 1 FROM {Auth}.account_banned b WHERE b.id=a.id AND b.active=1 AND (b.unbandate=b.bandate OR b.unbandate>UNIX_TIMESTAMP())) banned FROM {Auth}.account a WHERE {field}=@value",c);
        cmd.Parameters.AddWithValue("@minimum",options().MinimumGmLevel);cmd.Parameters.AddWithValue("@value",value);await using var r=await cmd.ExecuteReaderAsync(token);if(!await r.ReadAsync(token))return null;
        var name=r.GetString("username");return new(options().AuthDomainId,r.GetUInt32("id"),name,(byte[])r["salt"],(byte[])r["verifier"],r.IsDBNull(r.GetOrdinal("totp_secret"))?null:(byte[])r["totp_secret"],r.GetString("email"),r.GetInt32("gm"),r.GetBoolean("globalgm"),r.GetBoolean("banned"),Technical(name));
    }
    public async Task<bool> HasHumanAdminAsync(CancellationToken token=default)
    {
        await using var c=await Open(null,token);await using var cmd=new MySqlCommand($"SELECT DISTINCT a.username FROM {Auth}.account a JOIN {Auth}.account_access aa ON aa.id=a.id WHERE aa.RealmID=-1 AND aa.gmlevel>=@minimum",c);cmd.Parameters.AddWithValue("@minimum",options().MinimumGmLevel);await using var r=await cmd.ExecuteReaderAsync(token);while(await r.ReadAsync(token))if(!Technical(r.GetString(0)))return true;return false;
    }
    private async Task<bool> Update(GameSecurityAccount a,string assignment,Dictionary<string,object?> values,CancellationToken token)
    {
        await using var c=await Open(null,token);await using var cmd=new MySqlCommand($"UPDATE {Auth}.account SET {assignment} WHERE id=@id AND salt=@salt AND verifier=@verifier AND totp_secret <=> @factor AND email=@expectedemail",c);cmd.Parameters.AddWithValue("@expectedemail",a.Email);cmd.Parameters.AddWithValue("@id",a.Id);cmd.Parameters.AddWithValue("@salt",a.Salt);cmd.Parameters.AddWithValue("@verifier",a.Verifier);cmd.Parameters.AddWithValue("@factor",a.Totp??(object)DBNull.Value);foreach(var v in values)cmd.Parameters.AddWithValue(v.Key,v.Value??DBNull.Value);return await cmd.ExecuteNonQueryAsync(token)==1;
    }
    public Task<bool> ReplaceFactorAsync(GameSecurityAccount a,byte[]? replacement,CancellationToken token=default)=>Update(a,"totp_secret=@replacement",new(){{"@replacement",replacement}},token);
    public Task<bool> ChangeEmailAsync(GameSecurityAccount a,string email,CancellationToken token=default)=>Update(a,"email=@email",new(){{"@email",email}},token);
    public Task<bool> ChangePasswordAsync(GameSecurityAccount a,byte[] salt,byte[] verifier,CancellationToken token=default)=>Update(a,"salt=@nextsalt,verifier=@nextverifier,session_key=NULL",new(){{"@nextsalt",salt},{"@nextverifier",verifier}},token);
    public async Task<GameSecurityAccount> CreateAsync(string name,byte[] salt,byte[] verifier,string email,byte[]? factor,bool admin,string bootstrapConnection="",CancellationToken token=default)
    {
        name=WotlkCredentials.AccountName(name);if(Technical(name))throw new DemoException("Ez technikai accountnév.");
        if(admin&&string.IsNullOrWhiteSpace(bootstrapConnection))throw new DemoException("Az első admin létrehozásához egyszeri telepítési adatbázis-jogosultság szükséges.",409);
        await using var c=await Open(admin?bootstrapConnection:null,token);
        // A DB advisory lock also serializes first-admin creation across independent portal instances.
        var lockName="realmportal-bootstrap-"+SecurityProtector.Hash(options().AuthDatabase.ToUpperInvariant())[..32];
        await using(var l=new MySqlCommand("SELECT GET_LOCK(@name,10)",c)){l.Parameters.AddWithValue("@name",lockName);if(Convert.ToInt32(await l.ExecuteScalarAsync(token))!=1)throw new DemoException("Másik telepítés van folyamatban.",409);}
        try
        {
            if(admin&&await HasHumanAdminAsync(token))throw new DemoException("Már létezik emberi admin. Jelentkezz be a meglévő GM-accounttal.",409);
            await using var tx=await c.BeginTransactionAsync(token);
            await using var cmd=new MySqlCommand($"INSERT INTO {Auth}.account(username,salt,verifier,expansion,email,reg_mail,joindate,totp_secret) VALUES(@name,@salt,@verifier,2,@email,@email,NOW(),@factor)",c,tx);
            cmd.Parameters.AddWithValue("@name",name);cmd.Parameters.AddWithValue("@salt",salt);cmd.Parameters.AddWithValue("@verifier",verifier);cmd.Parameters.AddWithValue("@email",email);cmd.Parameters.AddWithValue("@factor",factor??(object)DBNull.Value);
            try{await cmd.ExecuteNonQueryAsync(token);}catch(MySqlException e)when(e.Number==1062){throw new DemoException("Ez az accountnév már foglalt.",409);}
            var id=checked((uint)cmd.LastInsertedId);
            await using(var realms=new MySqlCommand($"INSERT INTO {Auth}.realmcharacters(realmid,acctid,numchars) SELECT id,@id,0 FROM {Auth}.realmlist",c,tx)){realms.Parameters.AddWithValue("@id",id);await realms.ExecuteNonQueryAsync(token);}
            if(admin){if(factor is null)throw new InvalidOperationException("First admin requires a verified factor.");await using var gm=new MySqlCommand($"INSERT INTO {Auth}.account_access(id,gmlevel,RealmID) VALUES(@id,3,-1)",c,tx);gm.Parameters.AddWithValue("@id",id);await gm.ExecuteNonQueryAsync(token);}
            await tx.CommitAsync(token);return (await FindIdAsync(id.ToString(),token))??throw new DemoException("Az account visszaellenőrzése nem sikerült.",503);
        }
        finally{await using var unlock=new MySqlCommand("SELECT RELEASE_LOCK(@name)",c);unlock.Parameters.AddWithValue("@name",lockName);await unlock.ExecuteScalarAsync(CancellationToken.None);}
    }
}

public static class NativeTotp
{
    public static bool MasterMatches(string? digest,string master)
    {
        if(string.IsNullOrEmpty(digest))return master.Length==0;if(master.Length is <1 or >32||master.Any(c=>!Uri.IsHexDigit(c)))return false;
        var limits=System.Text.RegularExpressions.Regex.Match(digest,@"\A\$argon2id\$v=19\$m=(\d+),t=(\d+),p=(\d+)\$");
        if(!limits.Success||!int.TryParse(limits.Groups[1].Value,out var memory)||memory is <8 or >262144||!int.TryParse(limits.Groups[2].Value,out var iterations)||iterations is <1 or >32||!int.TryParse(limits.Groups[3].Value,out var parallelism)||parallelism is <1 or >4)return false;
        var canonical=master.TrimStart('0').ToUpperInvariant();canonical=canonical.Length==0?"0":canonical.Length%2==0?canonical:"0"+canonical;
        try{return Isopoh.Cryptography.Argon2.Argon2.Verify(digest,canonical);}catch(Exception e)when(e is ArgumentException or FormatException or InvalidOperationException){return false;}
    }
    public static byte[] Encode(byte[] secret,string master)
    {
        if(master.Length==0)return secret.ToArray();var key=Convert.FromHexString(master.PadLeft(32,'0'));Array.Reverse(key);
        try{var iv=RandomNumberGenerator.GetBytes(12);var cipher=new byte[secret.Length];var tag=new byte[12];using var aes=new AesGcm(key,12);aes.Encrypt(iv,secret,cipher,tag);return cipher.Concat(iv).Concat(tag).ToArray();}finally{CryptographicOperations.ZeroMemory(key);}
    }
    public static long? Match(byte[] secret,string code,DateTimeOffset now)
    {if(secret.Length==0||code.Length!=6||code.Any(c=>c<'0'||c>'9'))return null;return MatchAt(secret,code,now);}
    private static long? MatchAt(byte[] secret,string code,DateTimeOffset now){var totp=new OtpNet.Totp(secret);for(var drift=-1;drift<=1;drift++){var at=now.AddSeconds(drift*30);if(SecurityProtector.Equal(totp.ComputeTotp(at.UtcDateTime),code))return at.ToUnixTimeSeconds()/30;}return null;}
    public static TotpEnrollment Enrollment(string id,string name,string issuer,byte[] secret,DateTimeOffset expiry)
    {
        var encoded=OtpNet.Base32Encoding.ToString(secret);var uri="otpauth://totp/"+Uri.EscapeDataString(issuer+":"+name)+"?secret="+encoded+"&issuer="+Uri.EscapeDataString(issuer)+"&algorithm=SHA1&digits=6&period=30";
        using var data=QRCoder.QRCodeGenerator.GenerateQrCode(uri,QRCoder.QRCodeGenerator.ECCLevel.M);using var qr=new QRCoder.SvgQRCode(data);return new(id,encoded,uri,qr.GetGraphic(4),expiry);
    }
}
