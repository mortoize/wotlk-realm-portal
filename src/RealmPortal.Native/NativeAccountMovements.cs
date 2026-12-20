using System.Globalization;
using MySqlConnector;
using RealmPortal.Contracts;

namespace RealmPortal.Native;

public sealed record MovementNativeProjection(MovementCharacter[] Characters,string Price,int PolicyRevision,string[] Blockers,string[] Consequences);
public sealed partial class NativeBackend
{
    public async Task<MovementAvailability> GetMovementAvailabilityAsync(CancellationToken token)
    {var settings=(await portalState.ReadConfiguration(token)).Settings;return new(settings.Services.GetValueOrDefault("transfer"),settings.Services.GetValueOrDefault("merge"),false);}
    /// <summary>Trusted Functions workflow projection; IDs come from its persisted, authorized movement request.</summary>
    public async Task<MovementNativeProjection> PreviewAccountMovementAsync(string sourceId,string? targetId,string kind,string realmId,string? characterId,CancellationToken token)
    {
        if(kind is not ("merge" or "transfer")||!uint.TryParse(sourceId,NumberStyles.None,CultureInfo.InvariantCulture,out var source)||source==0||targetId is not null&&(!uint.TryParse(targetId,NumberStyles.None,CultureInfo.InvariantCulture,out var target)||target==0))throw new DemoException("Érvénytelen átadási kérelem.");
        var settings=(await portalState.ReadConfiguration(token)).Settings;
        if(!settings.Services.GetValueOrDefault(kind))throw new DemoException("Az admin jelenleg nem engedélyezte ezt a szolgáltatást.",409);
        var realms=kind=="merge"?options.Realms:options.Realms.Where(x=>x.Id.ToString(CultureInfo.InvariantCulture)==realmId&&x.Enabled&&settings.Realms.Any(r=>r.Id==realmId&&r.Enabled)).ToArray();
        if(realms.Length==0)throw new DemoException("A realm nem elérhető.",404);
        var chosen=new List<CharacterInfo>();var blockers=new List<string>();
        foreach(var realm in realms){
            var where=" AND c.account=@account"+(kind=="transfer"?" AND c.guid=@guid":"");
            var rows=await Characters(realm,where,"c.guid",101,p=>{p.AddWithValue("@account",source);if(kind=="transfer")p.AddWithValue("@guid",characterId);},token);
            chosen.AddRange(rows.Select(x=>x.Private));
            if(rows.Count>100)blockers.Add("A karakterek teljes körét az üzemeltetőnek ellenőriznie kell.");
            if(targetId is not null){await using var db=await Open(token);await using var count=new MySqlCommand($"SELECT COUNT(*) FROM {C(realm)}.characters WHERE account=@account AND deleteDate IS NULL",db);count.Parameters.AddWithValue("@account",targetId);var total=Convert.ToInt32(await count.ExecuteScalarAsync(token),CultureInfo.InvariantCulture);if(total+rows.Count>10)blockers.Add("A célaccounton nincs elég karakterhely.");}
        }
        if(kind=="transfer"&&chosen.Count!=1)throw new DemoException("A karakter nem található.",404);
        if(chosen.Any(c=>c.Online))blockers.Add("Az érintett karaktereknek ki kell lépniük a világból.");
        if(chosen.Any(c=>c.IsBot||c.PendingServiceFlags!=0))blockers.Add("Bot vagy függő karakterművelet miatt az átadás nem indítható.");
        return new(chosen.OrderBy(c=>c.RealmId,StringComparer.Ordinal).ThenBy(c=>c.Id,StringComparer.Ordinal).Select(c=>new MovementCharacter(c.RealmId,c.Id,c.Name,c.Level,CatalogRules.Classes.GetValueOrDefault(c.ClassKey,c.ClassKey),c.Online,c.IsBot,c.Revision)).ToArray(),ServicePricing.Complete(settings.Prices).GetValueOrDefault(kind,"0"),settings.Revision,blockers.Distinct().ToArray(),kind=="merge"?["A forrásaccount karakterei és a fennmaradó SHARD a célaccountba kerülnek.","A forrásaccount lezárul; belépés és új karakter létrehozása nem engedélyezett.","A célaccount jelszava, e-mail-címe, TOTP-je és jogosultságai maradnak érvényesek.","A napi jutalom már felhasznált jogosultsága nem újul meg."]:["A kiválasztott karakter minden tartalmával a célaccountba kerül.","A két account profilja, SHARD-ja, jelszava és napi jogosultsága megmarad."]);
    }
}
