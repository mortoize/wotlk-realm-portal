using System.Numerics;
using RealmPortal.Contracts;
namespace RealmPortal.Dummy;

public sealed partial class DummyEngine
{
    public Task<QuoteInfo> CreateQuoteAsync(PortalActor a, QuoteRequest request, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested(); lock (gate)
        {
            State(a); if (!settings.Realms.Any(r => r.Id == request.RealmId && r.Enabled)) throw new DemoException("A realm nem elérhető."); var c = request.CharacterId is null ? null : Character(a, request.CharacterId); if (c is not null && c.RealmId != request.RealmId) throw new DemoException("A célkarakter másik realmen van.");
            var details = new List<string>(); var target = c?.Name ?? a.Name; var characterId = c?.Id; var revision = c?.Revision ?? 0; BigInteger price; string name;
            if (request.Kind == "ff")
            {
                Enabled("ff"); var f = request.FastForward ?? throw new DemoException("FastForward profil szükséges."); ValidateFastForward(f, c);
                if (f.Mode == "prepare") { target = a.Name + " · következő " + CatalogRules.Classes[f.ClassKey] + " karakter"; characterId = null; revision = 0; }
                price = Money(ServicePricing.FastForward(settings.Prices,f.Level,f.Gear)); name = "Karakter LVLUP · " + f.Mode + " · " + f.Level + " · " + f.Spec;
                details.AddRange(["Gear: " + f.Gear, "Spec: " + f.Spec, "Raidcél: " + (f.Gear == "pre-raid" ? CatalogRules.Raid(f.Level) : "Dungeon profil"), "Prepare → új karakter; Apply → jelenlegi karakter.", "Régi gear, második spec, gem/enchant/utazás a natív blueprint szerint; itt csak dummy állapot."]);
            }
            else if (request.Kind is "recipes" or "profession")
            {
                Enabled(request.Kind); if (c is null) throw new DemoException("Karakter szükséges."); var p = request.Profession ?? throw new DemoException("Szakma szükséges."); if (!CatalogRules.Professions.ContainsKey(p.Key) || !new[] { 75, 150, 225, 300, 375, 450 }.Contains(p.Rank)) throw new DemoException("Érvénytelen szakmacsomag.");
                if (State(a).Orders.Any(o => o.Status is "waiting" or "unknown" && quotes[o.QuoteId].Request.Profession?.Key == p.Key && quotes[o.QuoteId].CharacterId == c.Id)) throw new DemoException("Ehhez a szakmához már fut csomag. Előbb egyeztesd az eredményt.");
                var own = c.Professions.FirstOrDefault(x => x.Key == p.Key); var rank = own?.Rank ?? 0; var known = own?.KnownRecipes ?? 0; var catalog = CatalogRules.Recipeable(p.Key) ? Math.Min(5, p.Rank / 75) : 0; var missing = Math.Max(0, catalog - known);
                if (request.Kind == "recipes" && (own is null || !CatalogRules.Recipeable(p.Key))) throw new DemoException("A receptcsomaghoz ismert, receptekkel rendelkező szakma kell.");
                if (request.Kind == "recipes" && p.Rank > rank) throw new DemoException("A receptcsomag nem emel szakmaszintet. Ehhez szakmahúzás szükséges.");
                if (request.Kind == "profession" && p.Rank < rank) throw new DemoException("A szakmaszint nem csökkenthető.");
                if (request.Kind == "profession" && own is null && !CatalogRules.Secondary(p.Key) && c.Professions.Count(x => !x.Secondary) >= 2) throw new DemoException("Mindkét főszakmahely foglalt; másik szakmát nem törlünk automatikusan.");
                if (missing == 0 && (request.Kind == "recipes" || p.Rank == rank)) throw new DemoException("Nincs új tanulás vagy szintemelés; nem készül fizetendő rendelés.");
                price = missing * Money(settings.Prices["recipeUnit"]) + (request.Kind == "profession" ? ((Math.Max(0, p.Rank - rank) + 74) / 75) * Money(settings.Prices["professionBase"]) : 0); name = (request.Kind == "recipes" ? "Minden hiányzó recept" : "Szakmahúzás minden recepttel") + " · " + CatalogRules.Professions[p.Key];
                details.AddRange(["Szakmaszint: " + rank + (request.Kind == "profession" ? " → " + p.Rank : " (változatlan)"), "Már ismert: " + Math.Min(known, catalog) + " · új: " + missing, "Tréner, drop, vendor/reputáció és discovery források a teljes kompatibilis katalógusban.", "Másik kizáró szakmaág külön kizárásként szerepel. A számok szintetikus minták; a natív rank/szint/ismertség adapter még nincs bekötve."]);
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
            var q = new QuoteInfo(Guid.NewGuid().ToString("N"), request.Kind, name, request.RealmId, characterId, target, revision, price.ToString(), Now.AddMinutes(5), details.ToArray(), request); quotes[q.Id] = q; quoteOwners[q.Id] = a.AccountId; return Task.FromResult(q);
        }
    }
    private void Enabled(string kind) { if (!settings.Services.GetValueOrDefault(kind)) throw new DemoException("A szolgáltatás nincs engedélyezve."); }
    private static void ValidateFastForward(FastForwardOptions f, CharacterInfo? c)
    {
        if (f.Mode is not ("prepare" or "apply") || !CatalogRules.Specs.TryGetValue(f.ClassKey, out var specs) || !specs.Contains(f.Spec) || !new[] { 60, 70, 80 }.Contains(f.Level) || f.Gear is not ("normal" or "heroic" or "pre-raid") || f.Level == 60 && f.Gear == "heroic") throw new DemoException("Érvénytelen FastForward kombináció.");
        if (f.Mode == "apply" && (c is null || f.ClassKey != c.ClassKey || f.Level < c.Level)) throw new DemoException("Apply csak az adott kasztra, szintcsökkentés nélkül használható.");
    }
}
