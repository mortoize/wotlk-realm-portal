using System.Numerics;
using RealmPortal.Contracts;
namespace RealmPortal.Dummy;

public sealed partial class DummyEngine
{
    public Task<QuoteInfo> CreateQuoteAsync(PortalActor a, QuoteRequest request, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested(); lock (gate)
        {
            State(a); var adminProfession=request.Kind=="admin-character"&&request.AdminAction?.Action is "profession" or "recipes";if(adminProfession)Admin(a); if (!settings.Realms.Any(r => r.Id == request.RealmId && r.Enabled)) throw new DemoException("A realm nem elérhető."); var c = request.CharacterId is null ? null : Character(a, request.CharacterId,adminProfession); if (c is not null && c.RealmId != request.RealmId) throw new DemoException("A célkarakter másik realmen van.");
            var details = new List<string>(); var target = c?.Name ?? a.Name; var characterId = c?.Id; var revision = c?.Revision ?? 0; BigInteger price; string name;ProfessionQuoteDetails? professionDetails=null;
            if (request.Kind == "ff")
            {
                Enabled("ff"); var f = request.FastForward ?? throw new DemoException("FastForward profil szükséges."); ValidateFastForward(f, c);
                if (f.Mode == "prepare") { target = a.Name + " · következő " + CatalogRules.Classes[f.ClassKey] + " karakter"; characterId = null; revision = 0; }
                price = Money(ServicePricing.FastForward(settings.Prices,f.Level,f.Gear)); name = "Karakter LVLUP · " + f.Mode + " · " + f.Level + " · " + f.Spec;
                details.AddRange(["Gear: " + f.Gear, "Spec: " + f.Spec, "Raidcél: " + (f.Gear == "pre-raid" ? CatalogRules.Raid(f.Level) : "Dungeon profil"), "Prepare → új karakter; Apply → jelenlegi karakter.", "Régi gear, második spec, gem/enchant/utazás a natív blueprint szerint; itt csak dummy állapot."]);
            }
            else if (request.Kind is "recipes" or "profession"||adminProfession)
            {
                var kind=adminProfession?request.AdminAction!.Action:request.Kind;
                if(!adminProfession){Enabled(kind);if(settings.Professions?.Configured!=true)throw new DemoException("A profession szolgáltatást az admin még nem állította be.");}
                if(c is null)throw new DemoException("Karakter szükséges.");
                var p=request.Profession??throw new DemoException("Érvénytelen profession kérés.");p=p with{Key=ProfessionPolicyRules.Canonical(p.Key)};request=request with{Profession=p};
                if(State(a).Orders.Any(o=>o.Status is "waiting" or "queued" or "unknown"&&quotes[o.QuoteId].CharacterId==c.Id))throw new DemoException("Ehhez a célhoz már tartozik folyamatban lévő rendelés.",409);
                var preview=DummyProfessionPreview(c,kind,p,adminProfession);price=preview.Price;professionDetails=preview.Details;
                name=(kind=="profession"?"Profession boost":"Hiányzó recipe csomag")+" · "+professionDetails.Profession;
                details.Add("Online karakterre is kérhető; a következő normál játékosbelépéskor teljesül.");
                details.Add("Szintetikus minta; nem indult natív realm-művelet.");
            }
            else if (request.Kind == "store")
            {
                if (c is null) throw new DemoException("Célkarakter szükséges."); var p = DemoSeed.Products().FirstOrDefault(p => p.Id == request.ProductId && p.Eligible && StoreContentRules.Allows(p.Quality,p.Name) && p.Category is "weapon" or "armor" or "pet" or "mount") ?? throw new DemoException("Ez nem elérhető Store-termék."); price = Money(p.Price); name = p.Name + " · mintatermék"; details.AddRange([CatalogRules.Quality(p.Quality) + " · " + CatalogRules.Category(p.Category), "Forrás: " + p.Source, "1 db · Pre-ICC · " + p.Id + " (szintetikus, nem ItemID)", "Katalógus és árverzió: synthetic-pre-icc-v1", CatalogRules.CanUse(p, c) ? "A szint/kaszt mintafeltétele teljesül." : "A jelenlegi szint/kaszt alapján még nem használható; ez nem automatikus felszerelés.", "A natív kötés, egyediség és mount/pet ismertség a későbbi adapter feladata."]);
            }
            else if (request.Kind == "trade")
            {
                if (c is null) throw new DemoException("Célkarakter szükséges."); var o = DemoSeed.Offers().FirstOrDefault(o => o.Id == request.ProductId && o.RealmId == request.RealmId && (o.Kind != "item" || o.Quality == 4 && o.Tradable)) ?? throw new DemoException("Nem elérhető hirdetés."); if (o.SellerAccountId == a.AccountId) throw new DemoException("Saját hirdetés nem vásárolható meg."); price = Money(o.Price) + Money(settings.TradeFee); name = o.Name + " · mintavétel"; details.AddRange([o.Detail, "Teljes csomagár: " + o.Price + " SHARD · díj: " + settings.TradeFee + " SHARD", "Valódi letét vagy assetátadás nincs; csak a dummy rendelés és wallet állapota változik."]); details.AddRange(o.Manifest);
            }
            else
            {
                Enabled(request.Kind); if(request.Kind is "dm" or "pb"){if(OwnsAccess(State(a),request.RealmId,request.Kind))throw new DemoException("Ehhez a modulhoz már van hozzáférésed.",409);characterId=null;revision=0;target=a.Name;}else if(c is null)throw new DemoException("Karakter szükséges."); if (!settings.Prices.TryGetValue(request.Kind, out var amount)) throw new DemoException("Ismeretlen szolgáltatás."); price = Money(amount); name = request.Kind switch { "race" => "Race Change", "faction" => "Faction Change", "transfer" => "Character Transfer", "merge" => "Account Merge", "rename" => "Névváltoztatás", "customize" => "Kinézet megváltoztatása", "dm" => "Dungeon Master hozzáférés", "pb" => "Playerbots hozzáférés", _ => throw new DemoException("Ismeretlen szolgáltatás.") }; details.Add("Csak dummy teljesítés; natív jogosultság vagy belépési jelző nem változik.");
            }
            var q = new QuoteInfo(Guid.NewGuid().ToString("N"), request.Kind, name, request.RealmId, characterId, target, revision, price.ToString(), Now.AddMinutes(5), details.ToArray(), request,professionDetails); quotes[q.Id] = q; quoteOwners[q.Id] = a.AccountId; return Task.FromResult(q);
        }
    }
    private void Enabled(string kind) { if (!settings.Services.GetValueOrDefault(kind)) throw new DemoException("A szolgáltatás nincs engedélyezve."); }
    private static void ValidateFastForward(FastForwardOptions f, CharacterInfo? c)
    {
        if (f.Mode is not ("prepare" or "apply") || !CatalogRules.Specs.TryGetValue(f.ClassKey, out var specs) || !specs.Contains(f.Spec) || !new[] { 60, 70, 80 }.Contains(f.Level) || f.Gear is not ("normal" or "heroic" or "pre-raid") || f.Level == 60 && f.Gear == "heroic") throw new DemoException("Érvénytelen FastForward kombináció.");
        if (f.Mode == "apply" && (c is null || f.ClassKey != c.ClassKey || f.Level < c.Level)) throw new DemoException("Apply csak az adott kasztra, szintcsökkentés nélkül használható.");
    }
}
