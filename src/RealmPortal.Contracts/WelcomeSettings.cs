namespace RealmPortal.Contracts;

public sealed record WelcomeSettings(bool Enabled=true,Dictionary<string,string>? Messages=null,string ClientVersion="3.3.5a (12340)",string RealmListHost="");
public static class WelcomeRules
{
 public static void Validate(WelcomeSettings? settings)
 {
  if(settings is null)return;
  if(settings.ClientVersion is null||settings.ClientVersion.Length is <1 or >60||settings.ClientVersion.Any(char.IsControl)||settings.RealmListHost is null||settings.RealmListHost.Length>253||settings.Messages?.Count>30)throw new DemoException("Érvénytelen üdvözlőoldal-beállítás.");
  var host=settings.RealmListHost;
  if(host.Length>0&&(host.Any(char.IsWhiteSpace)||host.Any(char.IsControl)||Uri.CheckHostName(host)==UriHostNameType.Unknown))throw new DemoException("Érvénytelen realmlist cím. Csak hostnevet vagy IP-címet adj meg.");
  if(settings.Messages is not null&&settings.Messages.Any(m=>m.Key.Length is <2 or >10||!m.Key.All(c=>char.IsAsciiLetter(c)||c=='-')||m.Value is null||m.Value.Length>4000||m.Value.Any(c=>char.IsControl(c)&&c is not ('\n' or '\r' or '\t'))))throw new DemoException("Érvénytelen üdvözlőüzenet.");
 }
 public static string Message(WelcomeSettings settings,string language)=>settings.Messages?.GetValueOrDefault(language) is {Length:>0} localized?localized:settings.Messages?.GetValueOrDefault("en") is {Length:>0} english?english:settings.Messages?.GetValueOrDefault("hu")??"";
}
