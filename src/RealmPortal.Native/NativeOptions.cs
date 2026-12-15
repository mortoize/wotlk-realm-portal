using System.Text.RegularExpressions;
namespace RealmPortal.Native;

public sealed class NativeOptions
{
    public RealmPortal.Contracts.PortalSessionOptions Sessions { get; set; } = new();
    public string ConnectionString { get; set; } = "";
    public string AuthDomainId { get; set; } = "wotlk";
    public string StatePath { get; set; } = "";
    public string SecretsKey { get; set; } = "";
    public bool EnableAdminActions { get; set; }
    public string[] AllowedSoapHosts { get; set; } = [];
    public string PortalTitle { get; set; } = "WotLK";
    public uint[] ExcludedArmoryAccounts { get; set; } = [];
    public string AuthDatabase { get; set; } = "acore_auth";
    public string DbcRoot { get; set; } = "";
    public string TotpMasterSecret { get; set; } = "";
    public int MinimumGmLevel { get; set; } = 1;
    public bool RegistrationEnabled { get; set; } = true;
    public NativeRealm[] Realms { get; set; } = [];
    public void Validate()
    {
        Sessions.Validate();
        Identifier(AuthDatabase);
        if(EnableAdminActions&&(SecretsKey.Length!=64||SecretsKey.Any(c=>!Uri.IsHexDigit(c))))throw new InvalidOperationException("A 256-bit secrets key is required for native administration.");
        if(TotpMasterSecret.Length>32 || TotpMasterSecret.Any(c=>!Uri.IsHexDigit(c)))throw new InvalidOperationException("Invalid configured TOTP master secret.");
        if (string.IsNullOrWhiteSpace(ConnectionString) || string.IsNullOrWhiteSpace(AuthDomainId) || MinimumGmLevel is < 1 or > 3 || Realms.Length == 0 || Realms.Select(r => r.Id).Distinct().Count() != Realms.Length) throw new InvalidOperationException("Invalid native portal configuration.");
        foreach (var realm in Realms) { Identifier(realm.CharacterDatabase); Identifier(realm.WorldDatabase); if(!string.IsNullOrEmpty(realm.PlayerbotsDatabase))Identifier(realm.PlayerbotsDatabase); if (realm.Id < 1 || string.IsNullOrWhiteSpace(realm.Host) || realm.Port is < 1 or > 65535 || realm.SoapPort is <1 or >65535) throw new InvalidOperationException("Invalid native realm configuration."); }
    }
    internal static string Identifier(string name) => Regex.IsMatch(name, @"\A[A-Za-z0-9_]+\z", RegexOptions.CultureInvariant) ? "`" + name + "`" : throw new InvalidOperationException("Invalid configured SQL identifier.");
}
public sealed class NativeRealm
{
    public int Id { get; set; }
    public string CharacterDatabase { get; set; } = "";
    public string WorldDatabase { get; set; } = "";
    public string PlayerbotsDatabase { get; set; } = "";
    public string SoapHost { get; set; } = "";
    public int SoapPort { get; set; } = 7878;
    public string SoapUsername { get; set; } = "";
    public string SoapPassword { get; set; } = "";
    public string Host { get; set; } = "";
    public int Port { get; set; }
    public bool Enabled { get; set; } = true;
}
