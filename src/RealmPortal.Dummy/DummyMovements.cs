using System.Globalization;
using System.Numerics;
using System.Text.Json;
using RealmPortal.Contracts;

namespace RealmPortal.Dummy;

public sealed partial class DummyEngine
{
    public Task<MovementAvailability> GetMovementAvailabilityAsync(CancellationToken token)
    {token.ThrowIfCancellationRequested();lock(gate)return Task.FromResult(new MovementAvailability(settings.Services.GetValueOrDefault("transfer"),settings.Services.GetValueOrDefault("merge"),true));}
    private readonly HashSet<string> retiredAccounts=[];
    private readonly Dictionary<string,string> completedMovements=[];
    private static PortalActor MovementActor(string id)=>new("family-auth",id,id switch{"101"=>"TESTACCOUNT","102"=>"FAMILYTEST","9001"=>"SERVERADMIN",_=>throw new DemoException("Ismeretlen demo account.",403)},false);
    private MovementScope MovementScope(string sourceId,string? targetId,string kind,string realm,string? character)
    {
        var source=State(MovementActor(sourceId));var blockers=new List<string>();
        if(!settings.Services.GetValueOrDefault(kind))throw new DemoException("Az admin jelenleg nem engedélyezte ezt a szolgáltatást.",409);
        if(kind=="transfer"&&!settings.Realms.Any(x=>x.Id==realm&&x.Enabled))throw new DemoException("A realm nem elérhető.",404);
        var chosen=characters.Where(c=>c.AccountId==sourceId&&(kind=="merge"||c.RealmId==realm&&c.Id==character)).OrderBy(c=>c.RealmId,StringComparer.Ordinal).ThenBy(c=>c.Id,StringComparer.Ordinal).ToArray();
        if(kind=="transfer"&&chosen.Length!=1)throw new DemoException("A karakter nem található.",404);
        if(chosen.Any(c=>c.Online))blockers.Add("Az érintett karaktereknek ki kell lépniük a világból.");
        if(chosen.Any(c=>c.IsBot||c.PendingServiceFlags!=0))blockers.Add("Bot vagy függő karakterművelet miatt az átadás nem indítható.");
        var price=ServicePricing.Complete(settings.Prices).GetValueOrDefault(kind,"0");var fee=BigInteger.Parse(price,CultureInfo.InvariantCulture);
        if(source.Total-Held(source)<fee)blockers.Add("Nincs elegendő elérhető SHARD.");
        if(kind=="merge"&&(Held(source)>0||market.Values.Any(x=>(x.SellerId==sourceId||x.BuyerId==sourceId)&&x.Listing.Status is "active" or "reserving" or "sale-pending" or "return-pending")))blockers.Add("Előbb rendezd a függő rendeléseket és piaci letéteket.");
        if(targetId is not null){
            var target=State(MovementActor(targetId));
            foreach(var group in chosen.GroupBy(c=>c.RealmId))if(characters.Count(c=>c.AccountId==targetId&&c.RealmId==group.Key)+group.Count()>10)blockers.Add("A célaccounton nincs elég karakterhely.");
            if(kind=="merge"&&(Held(target)>0||market.Values.Any(x=>(x.SellerId==targetId||x.BuyerId==targetId)&&x.Listing.Status is "active" or "reserving" or "sale-pending" or "return-pending")))blockers.Add("Előbb rendezd a függő rendeléseket és piaci letéteket.");
        }
        var shards=kind=="merge"?BigInteger.Max(0,source.Total-fee).ToString(CultureInfo.InvariantCulture):"0";
        return new(chosen.Select(c=>new MovementCharacter(c.RealmId,c.Id,c.Name,c.Level,CatalogRules.Classes[c.ClassKey],c.Online,c.IsBot,c.Revision)).ToArray(),price,shards,blockers.Distinct().ToArray(),true,true,settings.Revision,kind=="merge"?["A forrásaccount karakterei és a fennmaradó SHARD a célaccountba kerülnek.","A forrásaccount lezárul; belépés és új karakter létrehozása nem engedélyezett.","A célaccount jelszava, e-mail-címe, TOTP-je és jogosultságai maradnak érvényesek.","A napi jutalom már felhasznált jogosultsága nem újul meg."]:["A kiválasztott karakter minden tartalmával a célaccountba kerül.","A két account profilja, SHARD-ja, jelszava és napi jogosultsága megmarad."]);
    }
    public Task<MovementScope> PreviewAccountMovementAsync(string sourceId,string? targetId,string kind,string realm,string? character,CancellationToken token)
    {token.ThrowIfCancellationRequested();lock(gate)return Task.FromResult(MovementScope(sourceId,targetId,kind,realm,character));}
    public Task ExecuteAccountMovementAsync(string id,MovementPlan plan,string realm,string? character,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();lock(gate){
            if(completedMovements.TryGetValue(id,out var prior)){if(prior!=plan.Hash)throw new DemoException("A kérelem tartalma megváltozott.",409);return Task.CompletedTask;}
            var current=MovementScope(plan.SourceId,plan.TargetId,plan.Kind,realm,character);
            if(current.Blockers.Length>0||JsonSerializer.Serialize(current)!=JsonSerializer.Serialize(plan.Scope))throw new DemoException("Az adatok megváltoztak. Új előnézet és mindkét jóváhagyás szükséges.",409);
            var source=State(MovementActor(plan.SourceId));var target=State(MovementActor(plan.TargetId));var fee=BigInteger.Parse(current.Price,CultureInfo.InvariantCulture);
            foreach(var selected in current.Characters){var c=characters.Single(x=>x.Id==selected.Guid&&x.RealmId==selected.Realm&&x.AccountId==plan.SourceId);Replace(c with{AccountId=plan.TargetId,Revision=c.Revision+1});}
            Credit(source,"Account szolgáltatás · Dummy",-fee,"movement-fee:"+id);
            if(plan.Kind=="merge"){
                var amount=source.Total;Credit(source,"Account Merge · Dummy",-amount,"movement-out:"+id);Credit(target,"Account Merge · Dummy",amount,"movement-in:"+id);
                if(source.ClaimedDay==Today)target.ClaimedDay=Today;
                retiredAccounts.Add(plan.SourceId);
            }
            audit.Insert(0,new(plan.SourceName,"Account "+plan.Kind,"Mindkét account jóváhagyta: "+plan.Hash,"Dummy: completed",Now));completedMovements[id]=plan.Hash;return Task.CompletedTask;
        }
    }
}
