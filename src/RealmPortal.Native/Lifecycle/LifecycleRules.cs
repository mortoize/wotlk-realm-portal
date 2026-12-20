using System.Text.RegularExpressions;
using RealmPortal.Contracts;

namespace RealmPortal.Native.Lifecycle;

public static class LifecycleRules
{
    public static readonly string[] SourceRealms = ["Icecrown", "Lordaeron", "Blackrock", "Onyxia"];
    public static string Actor(PortalActor actor) => actor.AuthDomainId + ":" + actor.AccountId;
    public static void Request(string? id) { if (id is null || !Regex.IsMatch(id, @"\A[A-Za-z0-9_.:-]{1,64}\z", RegexOptions.CultureInvariant)) throw new DemoException("Érvénytelen kérésazonosító."); }
    public static void Realm(string? realm) { if (realm is null || !Regex.IsMatch(realm, @"\A[A-Za-z0-9_-]{1,32}\z", RegexOptions.CultureInvariant)) throw new DemoException("Érvénytelen realm."); }
    public static void Name(string? name) { if (name is null || !Regex.IsMatch(name, @"\A[\p{L}]{2,12}\z", RegexOptions.CultureInvariant)) throw new DemoException("Érvénytelen forráskarakternév."); }
    public static string[] Allowed(LifecyclePolicy policy) => policy.SourceRealms ?? SourceRealms;
    public static void Policy(LifecyclePolicy p)
    {
        Realm(p.Realm);
        if (p.Revision < 0 || p.AccountLimit is < 1 or > 10 || p.MaximumLevel is < 1 or > 80 || Allowed(p).Length is < 1 or > 4 || Allowed(p).Distinct().Count() != Allowed(p).Length || Allowed(p).Any(r => !SourceRealms.Contains(r))) throw new DemoException("Érvénytelen migrálási szabály.");
    }
    public static void Query(string? search, int page) { if (search is null || search.Length > 80 || search.Any(char.IsControl) || page is < 1 or > 10000) throw new DemoException("Érvénytelen keresés."); }
    public static void SameDraft(MigrationRequestRow old, string realm, string sourceRealm, string sourceName)
    { if (old.Realm != realm || old.SourceRealm != sourceRealm || !old.SourceName.Equals(sourceName, StringComparison.OrdinalIgnoreCase)) throw new DemoException("A kérés azonosítója már más adatokhoz tartozik.", 409); }
    public static LifecycleReadiness Readiness(bool synthetic) => new(false, false, false,
        ["Forráskarakter hiteles ellenőrzője szükséges.", "Új karakter biztonságos natív létrehozása szükséges.", "A restore natív végrehajtásának ellenőrzése szükséges."], synthetic);
}
