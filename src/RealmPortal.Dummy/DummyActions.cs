using System.Text.Json;
using RealmPortal.Contracts;
namespace RealmPortal.Dummy;

public sealed partial class DummyEngine
{
    private string Apply(PortalActor a, AccountState s, CommandRequest r)
    {
        switch (r.Operation)
        {
            case DemoOperation.TopUp:
                if (!settings.Providers.Any(x => x.Id == "dummy" && x.Enabled)) throw new DemoException("A Dummy provider nincs engedélyezve.");
                Credit(s, "Dummy feltöltés", Money(r.Amount, true), r.RequestId); return "SHARD jóváírva a dummy walletben. Valódi vásárlás és fizetési adat nélkül.";
            case DemoOperation.SetActivity:
                if (r.Value is not ("no" or "pending" or "human" or "bot" or "expired")) throw new DemoException("Érvénytelen aktivitás."); s.Activity = r.Value; s.ProofDay = r.Value == "human" ? Today : r.Value == "expired" ? Today.AddDays(-1) : null; if (settings.AutomaticRewards) Reward(s); return "A világba lépés bizonyítéka kizárólag helyi szimuláció.";
            case DemoOperation.ClaimReward:
                if (settings.AutomaticRewards) throw new DemoException("Automatikus módban a jóváírást a bizonyíték váltja ki."); if (s.Activity != "human" || s.ProofDay != Today) throw new DemoException("Mai, igazolt emberi világba lépés szükséges."); if (s.ClaimedDay == Today) throw new DemoException("A mai jutalom már jóváírva.", 409); Reward(s); return "A mai jutalom egyszer jóváírva.";
            case DemoOperation.ConfirmQuote:
                if (r.QuoteId is null || !quotes.TryGetValue(r.QuoteId, out var q) || quoteOwners[q.Id] != a.AccountId) throw new DemoException("Az ajánlat nem található."); if (q.ExpiresAt <= Now) throw new DemoException("Az ajánlat lejárt; kérj újat.", 409);
                if (q.CharacterId is not null) { var c = Character(a, q.CharacterId); if (c.RealmId != q.RealmId || c.Revision != q.Revision) throw new DemoException("A cél állapota megváltozott; kérj új ajánlatot.", 409); }
                if (q.Kind is not ("store" or "trade")) Enabled(q.Kind);
                if(OwnsAccess(s,q.RealmId,q.Kind))throw new DemoException("Ehhez a modulhoz már van hozzáférésed.",409);
                if (s.Orders.Any(o => o.QuoteId == q.Id)) return "Az ajánlat korábbi mintarendelése már létezik; új foglalás nem történt.";
                if (q.Request.Profession is { } profession && s.Orders.Any(o => o.Status is "waiting" or "unknown" && quotes[o.QuoteId].CharacterId == q.CharacterId && quotes[o.QuoteId].Request.Profession?.Key == profession.Key)) throw new DemoException("Ehhez a szakmához már fut csomag.", 409);
                if (s.Total - Held(s) < Money(q.Price)) throw new DemoException("Nincs elegendő elérhető SHARD.", 409);
                s.Orders.Insert(0, new("MINTA-" + (nextOrder++).ToString("D4"), q.Name, q.Target, q.RealmId, q.Price, q.Kind is "profession" or "recipes"?"queued":"waiting", q.Id, Now, "Dummy állapot; natív teljesítési nyugta nem készült.")); return "Mintarendelés rögzítve, SHARD lefoglalva. Valódi realm-művelet nem indult.";
            case DemoOperation.ResolveOrder:
                var holder = s; var order = holder.Orders.FirstOrDefault(x => x.Id == r.QuoteId);
                if (order is null && a.IsAdmin) { holder = accounts.Values.FirstOrDefault(x => x.Orders.Any(o => o.Id == r.QuoteId)) ?? throw new DemoException("Nem található rendelés."); order = holder.Orders.First(x => x.Id == r.QuoteId); }
                if (order is null) throw new DemoException("Nem található saját rendelés.", 404); if (order.Status is "success" or "completed" or "no_changes" or "failed") return "A mintarendelés már lezárt; nem terheltük meg újra.";
                if (order.Status == "unknown" && !a.IsAdmin) return "Az eredeti eredmény továbbra is egyeztetésre vár. A foglalás megmaradt.";
                var status = r.Value ?? "success"; if (status is not ("success" or "failed" or "unknown" or "no_changes")) throw new DemoException("Érvénytelen mintaeredmény.");
                if (status == "success") { CompleteCharacter(quotes[order.QuoteId]); Credit(holder, order.Name, -Money(order.Price), order.Id); }
                if (status == "failed") holder.Ledger.Insert(0, new("Foglalás felszabadítva", "0", order.Id, Now));
                if(status=="success"&&quotes[order.QuoteId].Kind is "profession" or "recipes")status="completed";
                holder.Orders[holder.Orders.FindIndex(x => x.Id == order.Id)] = order with { Status = status }; if (a.IsAdmin) audit.Insert(0, new(a.Name, "Rendelés egyeztetése · " + order.Id, r.Reason ?? "Dummy állapotfrissítés", status, Now)); return status == "unknown" ? "Bizonytalan mintaeredmény; a foglalás megmaradt." : "Dummy eredmény: " + status + ". Ez nem igazol natív teljesítést.";
            case DemoOperation.Unstuck:
                var u = Character(a, r.CharacterId); if (u.Online) throw new DemoException("Jelentkezz ki a karakterrel; az Unstuck offline használható."); if (s.Unstuck.GetValueOrDefault(u.Id) > Now) throw new DemoException("A karakter 30 perces minta-cooldownja még tart.", 409);
                var destination = u.Homebind ?? u.Capital; Replace(u with { Position = destination, Revision = u.Revision + 1 }); s.Unstuck[u.Id] = Now.AddMinutes(30); return "Ingyenes dummy Unstuck: " + destination + ". SHARD nem fogyott; valódi teleportálás nincs.";
            case DemoOperation.SaveSettings:
                WelcomeRules.Validate(r.Settings?.Welcome);
                Admin(a); var next = r.Settings ?? throw new DemoException("Beállítás szükséges."); AdminPolicyRules.Validate(next.Policies);ProfessionPolicyRules.Validate(next.Professions); if(r.ProviderCredentials is {Length:>0})throw new DemoException("Provider secret csak natív tárolással menthető."); foreach (var amount in next.Prices.Values) Money(amount); Money(next.TradeFee); if (!new[] { 24, 48, 72 }.Contains(next.ListingHours)) throw new DemoException("Érvénytelen hirdetési idő."); ValidateRealms(next.Realms); if (next.Providers.Any(x => x.Id != "dummy" && x.Enabled)) throw new DemoException("Ebben a skeletonban csak a Dummy provider aktiválható.");
                if (next.Theme is not ("dalaran" or "icecrown" or "chronicle")) throw new DemoException("Ismeretlen sablon.");
                ServicePricing.Validate(next.Prices,next.Services); settings = CompleteSettings(JsonSerializer.Deserialize<AdminSettings>(JsonSerializer.Serialize(next))!); foreach (var account in accounts.Values) if (settings.AutomaticRewards) Reward(account); audit.Insert(0, new(a.Name, "Webes mintabeállítások", r.Reason ?? "Minta mentése", "Csak memóriában", Now)); return "Dummy adminbeállítások mentve. Sem SOAP-címre, sem payment providerhez nem kapcsolódtunk.";
            case DemoOperation.CharacterAction:
                if(r.QuoteId is {} adminQuoteId&&quotes.TryGetValue(adminQuoteId,out var adminQuote)&&adminQuote.Kind=="admin-character"&&adminQuote.Request.AdminAction?.Action is "profession" or "recipes")
                {
                    Admin(a);if(quoteOwners[adminQuote.Id]!=a.AccountId||adminQuote.ExpiresAt<=Now)throw new DemoException("Az előnézet lejárt.",409);CompleteCharacter(adminQuote);audit.Insert(0,new(a.Name,"Profession · dummy",adminQuote.Request.AdminAction?.Reason??"","Szintetikus teljesítés; SHARD-terhelés nélkül.",Now));return "Admin mintaművelet teljesült; nincs SHARD-terhelés.";
                }
                Admin(a); if ((r.Reason?.Length??0)>500) throw new DemoException("Az indok legfeljebb 500 karakter lehet."); var c2 = Character(a, r.CharacterId, true); if (r.ExpectedRevision != c2.Revision || r.RealmId != c2.RealmId) throw new DemoException("A cél állapota vagy realmje megváltozott; ellenőrizd újra a műveletet.", 409); CharacterActionRules.Validate(r.Value??"",c2,r.FastForward?.Mode); string outcome;
                switch (r.Value)
                {
                    case "level": if (r.Level is null or < 1 or > 80) throw new DemoException("A szint 1 és 80 között lehet."); Replace(c2 with { Level = r.Level.Value, Revision = c2.Revision + 1 }); outcome = c2.Level + " → " + r.Level; break;
                    case "ff": var f = r.FastForward ?? throw new DemoException("FF profil szükséges."); ValidateFastForward(f, c2); outcome = "Dummy FF job rögzítve: " + f.Mode + " · " + f.Level + " · " + f.Gear + " · " + f.Spec + ". Ez nem teljesítési nyugta."; break;
                    case "unstuck": if (c2.Online) throw new DemoException("Előbb jelentkezzen ki a karakter."); Replace(c2 with { Position = c2.Homebind ?? c2.Capital, IsDead=false, ResurrectionPending=false, Revision = c2.Revision + 1 }); outcome = "Dummy Unstuck → " + (c2.Homebind ?? c2.Capital); break;
                    case "rename": case "customize": case "race": case "faction": case "revive": case "kick": outcome = "Dummy művelet rögzítve: " + r.Value + ". Natív karakterállapotot nem módosít."; break;
                    default: throw new DemoException("Nem engedélyezett adminművelet.");
                }
                audit.Insert(0, new(a.Name, c2.Name + " · " + r.Value, r.Reason??"", outcome, Now)); return outcome;
            case DemoOperation.PreviewTransfer:
                var transfer = r.Value ?? "transfer"; if (transfer is not ("transfer" or "other" or "merge")) throw new DemoException("Ismeretlen fiókfolyamat."); if (transfer != "merge") Character(a, r.CharacterId); return transfer == "merge" ? "Accountösszevonási előnézet: karakterek + webes profil/ledger/rendelések; mindkét WotLK account igazolása kell. Új napi SHARD nincs. Valódi összevonás nem történt." : "Karaktertranszfer előnézete; a SHARD-wallet a forrásaccounton marad. Célaccount-igazolás, offline/botzár és kétoldali elfogadás kell. Valódi átadás nincs.";
            case DemoOperation.SaveSupportNote:
                Admin(a); var note = r.Value?.Trim();
                if (string.IsNullOrEmpty(note) || note.Length > 2000) throw new DemoException("A megjegyzés 1–2000 karakter lehet.");
                audit.Insert(0, new(a.Name, "Support · dummy", note, "Csak a Functions memóriájában", Now));
                return "A dummy supportmegjegyzés a Functions naplójába került.";
            case DemoOperation.ValidateTheme: Admin(a); ValidateTheme(r.Value); return "A theme-manifest alakja és színei érvényesek; csomagtelepítés nem történt.";
            case DemoOperation.ActivateTheme: Admin(a); ValidateTheme(r.Value); settings = settings with { ThemeManifest = r.Value! }; audit.Insert(0, new(a.Name, "Theme-minta", r.Reason ?? "Előnézet", "Validált tokenek memóriában", Now)); return "A saját theme mintája mentve; teljes RCL-template betöltés nincs.";
            case DemoOperation.ResetDemo:
                ResetTrade(a); accounts[a.AccountId] = new(); characters.RemoveAll(c => c.AccountId == a.AccountId); characters.AddRange(DemoSeed.Characters().Where(c => c.AccountId == a.AccountId&&!characters.Any(existing=>existing.Id==c.Id))); foreach (var id in quotes.Keys.Where(id => quoteOwners[id] == a.AccountId).ToArray()) { quotes.Remove(id); quoteOwners.Remove(id); }
                foreach (var key in requests.Keys.Where(k => k.StartsWith(a.AccountId + ":")).ToArray()) requests.Remove(key); return "Csak a saját dummy walletet és rendeléseket állítottuk alaphelyzetbe.";
            default: throw new DemoException("Ismeretlen művelet.");
        }
    }
    private void CompleteCharacter(QuoteInfo q)
    {
        if (q.CharacterId is null) return; var c = characters.FirstOrDefault(c => c.Id == q.CharacterId); if (c is null) return; var profileKind=q.Kind=="admin-character"?q.Request.AdminAction!.Action:q.Kind; if (c.AccountId != quoteOwners[q.Id]&&q.Kind!="admin-character") throw new DemoException("A tulajdonos megváltozott; egyeztetés szükséges.", 409); if (profileKind is "ff" or "profession" or "recipes" && c.Revision != q.Revision) throw new DemoException("A karakter állapota megváltozott; az eredeti művelet egyeztetendő.", 409);
        if (q.Kind == "ff" && q.Request.FastForward is { Mode: "apply" } f) { Replace(c with { Level = f.Level, Spec = f.Spec, Revision = c.Revision + 1 }); }
        if (profileKind is "recipes" or "profession" && q.Request.Profession is { } p) { var list = c.Professions.ToList(); var old = list.FirstOrDefault(x => ProfessionPolicyRules.Canonical(x.Key)==p.Key); if(old is not null)list.Remove(old);var definition=ProfessionDefinitions.Single(x=>x.Key==p.Key);list.Add(new(p.Key,definition.Name,450,(old?.KnownRecipes??0)+(q.Profession?.NewRecipes??0),!definition.Primary)); Replace(c with { Professions = list.ToArray(), Revision = c.Revision + 1 }); }
    }
    private static void ValidateTheme(string? text)
    {
        try { using var doc = JsonDocument.Parse(text ?? ""); var root = doc.RootElement; if (root.GetProperty("schemaVersion").GetInt32() != 1 || root.GetProperty("kind").GetString() != "theme" || root.GetProperty("extends").GetString() is not ("dalaran" or "icecrown" or "chronicle")) throw new DemoException("Nem támogatott theme-séma."); foreach (var token in root.GetProperty("tokens").EnumerateObject()) { if (token.Name is not ("primary" or "onPrimary")) throw new DemoException("Ismeretlen theme-token."); var color = token.Value.GetString() ?? ""; if (color.Length != 7 || color[0] != '#' || color.Skip(1).Any(c => !Uri.IsHexDigit(c))) throw new DemoException("A szín #RRGGBB formátumú legyen."); } }
        catch (JsonException) { throw new DemoException("Érvénytelen JSON-manifest."); }
        catch (KeyNotFoundException) { throw new DemoException("Hiányos theme-manifest."); }
        catch (InvalidOperationException) { throw new DemoException("A theme-manifest mezőtípusai hibásak."); }
        catch (FormatException) { throw new DemoException("A theme-manifest mezőértékei hibásak."); }
    }
}
