using System.Collections.Concurrent;
using System.Globalization;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using MySqlConnector;
using RealmPortal.Contracts;
namespace RealmPortal.Native;

public sealed partial class NativeBackend : IPortalBackend
{
    private readonly NativeOptions options;
    private readonly TimeProvider time;
    private readonly ConcurrentDictionary<string, NativeSession> sessions = new(StringComparer.Ordinal);
    private readonly string auth;
    private readonly NativeDbc dbc;
    private readonly NativePortalState portalState;
    private readonly RealmPortal.Native.Security.IAccountSecurityGate? security;
    private readonly RealmPortal.Native.Payments.PortalPayments? paymentService;
    private readonly NativeSoap soap=new(new HttpClient{Timeout=TimeSpan.FromSeconds(45)});
    private sealed record NativeSession(uint AccountId, bool Admin, string Fingerprint, DateTimeOffset ExpiresAt, DateTimeOffset IssuedAt, bool SecurityOnly=false);
    private sealed record NativeAccount(uint Id, string Name, byte[] Salt, byte[] Verifier, byte[]? Totp, bool Banned, bool Locked, string LastIp, int GmLevel);

    public NativeBackend(NativeOptions options, TimeProvider? time = null, RealmPortal.Native.Persistence.IPortalDocumentStore? store = null, RealmPortal.Native.Payments.IPaymentRepository? payments = null, RealmPortal.Native.Payments.IPaymentGatewayFactory? gateways = null, RealmPortal.Native.Payments.PaymentOptions? paymentOptions = null, RealmPortal.Native.Security.IAccountSecurityGate? security = null, RealmPortal.Native.Persistence.PortalDataOptions? data = null)
    {
        options.Validate(); this.options = options; this.time = time ?? TimeProvider.System;this.security=security;professionCatalogCache=new(this.time);
        auth = NativeOptions.Identifier(options.AuthDatabase); dbc = new(options.DbcRoot); portalState=new(options,store);
        if(payments is not null&&gateways is not null)paymentService=new(portalState,payments,gateways,paymentOptions??new(),this.time);
        if(data is {Provider:"MySql"}){serviceOrders=new(data);playerServices=new(serviceOrders,new PlayerGateway(this),this.time);storeCatalog=new(data);tradeStore=new(data);}
    }
    private async Task<MySqlConnection> Open(CancellationToken token)
    {
        var connection = new MySqlConnection(options.ConnectionString);
        try { await connection.OpenAsync(token); return connection; } catch { await connection.DisposeAsync(); throw; }
    }
    private string GmSql => "COALESCE((SELECT MAX(gmlevel) FROM " + auth + ".account_access aa WHERE aa.id=a.id AND (aa.RealmID=-1 OR aa.RealmID IN (" + string.Join(',', options.Realms.Select(r=>r.Id).DefaultIfEmpty(-2)) + "))),0)";
    private async Task<NativeAccount?> Account(string condition, object value, CancellationToken token)
    {
        await using var connection = await Open(token);
        await using var command = new MySqlCommand($"SELECT a.id,a.username,a.salt,a.verifier,a.totp_secret,a.locked,a.last_ip,{GmSql} gm,EXISTS(SELECT 1 FROM {auth}.account_banned b WHERE b.id=a.id AND b.active=1 AND (b.unbandate=b.bandate OR b.unbandate>UNIX_TIMESTAMP())) banned FROM {auth}.account a WHERE {condition}=@value", connection);
        command.Parameters.AddWithValue("@value", value);
        await using var row = await command.ExecuteReaderAsync(token);
        return await row.ReadAsync(token) ? new(row.GetUInt32("id"),row.GetString("username"),(byte[])row["salt"],(byte[])row["verifier"],row.IsDBNull(row.GetOrdinal("totp_secret"))?null:(byte[])row["totp_secret"],row.GetBoolean("banned"),row.GetBoolean("locked"),row.GetString("last_ip"),row.GetInt32("gm")) : null;
    }
    private async Task<bool> IpBanned(string? address, CancellationToken token)
    {
        if (string.IsNullOrEmpty(address)) return false;
        await using var connection = await Open(token);
        await using var command = new MySqlCommand($"SELECT EXISTS(SELECT 1 FROM {auth}.ip_banned WHERE ip=@ip AND (unbandate=bandate OR unbandate>UNIX_TIMESTAMP()))",connection);
        command.Parameters.AddWithValue("@ip",address); return Convert.ToBoolean(await command.ExecuteScalarAsync(token),CultureInfo.InvariantCulture);
    }
    private static DemoException LoginRejected() => new("Érvénytelen account, jelszó vagy ellenőrzőkód.",401);
    private static string Fingerprint(NativeAccount a) => Convert.ToHexString(SHA256.HashData(a.Verifier.Concat(a.Salt).Concat(a.Totp??[]).Concat(new byte[]{a.Totp is null?(byte)0:(byte)1}).ToArray()));
    private static string TokenKey(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    public async Task<DemoLoginResponse> AuthenticateAsync(DemoLoginRequest request, CancellationToken token = default)
    {
        string name;
        try { name = WotlkCredentials.AccountName(request.Account); WotlkCredentials.ValidatePassword(request.Password); } catch(DemoException) { throw LoginRejected(); }
        if(request.Area is not ("player" or "admin")) throw LoginRejected();
        var account = await Account("a.username",name,token);
        if(account is null || account.Banned || !WotlkCredentials.Verify(name,request.Password!,account.Salt,account.Verifier) ||
            account.Locked && account.LastIp != request.ClientAddress || await IpBanned(request.ClientAddress,token) ||
            request.Area == "admin" && account.GmLevel < options.MinimumGmLevel) throw LoginRejected();
        var securityOnly=security is not null&&await security.CheckLoginAsync(account.Id.ToString(CultureInfo.InvariantCulture),request.Code,request.RecoveryCode,token);
        if(security is null&&account.Totp is not null)
        {
            try{var secret=WotlkCredentials.TotpSecret(account.Totp,options.TotpMasterSecret);try{if(!WotlkCredentials.VerifyTotp(secret,request.Code,time.GetUtcNow()))throw LoginRejected();}finally{CryptographicOperations.ZeroMemory(secret);}}
            catch(CryptographicException){throw LoginRejected();}
        }
        var admin = request.Area == "admin";
        foreach(var old in sessions.Where(p=>p.Value.ExpiresAt<=time.GetUtcNow()).Select(p=>p.Key)) sessions.TryRemove(old,out _);
        if(sessions.Count>=10000) throw new DemoException("A szolgáltatás átmenetileg nem érhető el.",503);
        var access = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        sessions[TokenKey(access)]=new(account.Id,admin,Fingerprint(account),time.GetUtcNow().Add(securityOnly?TimeSpan.FromMinutes(PortalSessionOptions.EnrollmentMinutes):options.Sessions.Idle(admin)),time.GetUtcNow(),securityOnly);
        return new(new(options.AuthDomainId,account.Id.ToString(CultureInfo.InvariantCulture),account.Name,admin,SecurityOnly:securityOnly),access);
    }
    public async Task<PortalActor> ResolveSessionAsync(string? access, CancellationToken token = default)
    {
        if(access is null || access.Length!=64 || !sessions.TryGetValue(TokenKey(access),out var session) || (session.ExpiresAt<=time.GetUtcNow() || session.IssuedAt.AddMinutes(options.Sessions.AbsoluteMinutes)<=time.GetUtcNow())) throw new DemoException("A munkamenet lejárt. Jelentkezz be újra.",401);
        var account=await Account("a.id",session.AccountId,token);
        if(account is null || account.Banned || Fingerprint(account)!=session.Fingerprint || session.Admin && account.GmLevel<options.MinimumGmLevel)
        { sessions.TryRemove(TokenKey(access),out _); throw new DemoException("A munkamenet lejárt. Jelentkezz be újra.",401); }
        var restricted=session.SecurityOnly||account.Totp is null&&security is not null&&await security.IsRequiredAsync(account.Id.ToString(CultureInfo.InvariantCulture),token);
        var now=time.GetUtcNow();
        var expiry=restricted?(session.SecurityOnly?session.ExpiresAt:DateTimeOffset.Compare(session.ExpiresAt,now.AddMinutes(PortalSessionOptions.EnrollmentMinutes))<0?session.ExpiresAt:now.AddMinutes(PortalSessionOptions.EnrollmentMinutes)):now.Add(options.Sessions.Idle(session.Admin));
        var absolute=session.IssuedAt.AddMinutes(options.Sessions.AbsoluteMinutes);if(expiry>absolute)expiry=absolute;
        sessions.TryUpdate(TokenKey(access),session with{ExpiresAt=expiry,SecurityOnly=restricted},session);
        return new(options.AuthDomainId,account.Id.ToString(CultureInfo.InvariantCulture),account.Name,session.Admin,access,restricted);
    }
    public Task<PortalActor> GetSessionAsync(PortalActor actor, CancellationToken token = default) => ResolveSessionAsync(actor.SessionToken,token);
    public Task RevokeSessionAsync(PortalActor actor, CancellationToken token = default)
    { token.ThrowIfCancellationRequested(); if(actor.SessionToken is not null)sessions.TryRemove(TokenKey(actor.SessionToken),out _);return Task.CompletedTask; }

    public async Task<RegistrationResult> RegisterAsync(RegistrationRequest request, CancellationToken token = default)
    {
        if(!options.RegistrationEnabled||!(await portalState.ReadConfiguration(token)).Settings.RegistrationEnabled) throw new DemoException("A regisztráció ebben a módban nem érhető el.",403);
        var name=WotlkCredentials.AccountName(request.Account); WotlkCredentials.ValidatePassword(request.Password,true);
        if(request.Password!=request.ConfirmPassword) throw new DemoException("A két jelszó nem egyezik.");
        var email=request.Email?.Trim()??"";
        if(email.Length>255 || email.Length>0 && (!MailAddress.TryCreate(email,out var parsed) || parsed.Address!=email)) throw new DemoException("Érvénytelen e-mail-cím.");
        if(await IpBanned(request.ClientAddress,token)) throw new DemoException("A regisztráció nem engedélyezett.",403);
        if(security is not null)return await security.RegisterAsync(request,token);
        var salt=RandomNumberGenerator.GetBytes(32); var verifier=WotlkCredentials.Verifier(name,request.Password,salt);
        await using var connection=await Open(token);await using var transaction=await connection.BeginTransactionAsync(token);
        try
        {
            await using var insert=new MySqlCommand($"INSERT INTO {auth}.account(username,salt,verifier,expansion,reg_mail,email,joindate) VALUES(@name,@salt,@verifier,2,@email,@email,NOW())",connection,transaction);
            insert.Parameters.AddWithValue("@name",name);insert.Parameters.AddWithValue("@salt",salt);insert.Parameters.AddWithValue("@verifier",verifier);insert.Parameters.AddWithValue("@email",email.ToUpperInvariant());await insert.ExecuteNonQueryAsync(token);
            await using var realms=new MySqlCommand($"INSERT INTO {auth}.realmcharacters(realmid,acctid,numchars) SELECT id,@id,0 FROM {auth}.realmlist",connection,transaction);
            realms.Parameters.AddWithValue("@id",insert.LastInsertedId);await realms.ExecuteNonQueryAsync(token);await transaction.CommitAsync(token);
        }
        catch(MySqlException e) when(e.Number==1062) { throw new DemoException("Ez az accountnév már foglalt.",409); }
        return new(name,"A WotLK account elkészült. Jelentkezz be a játékban vagy a portálon.");
    }
}
