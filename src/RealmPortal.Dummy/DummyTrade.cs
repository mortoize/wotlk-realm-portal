using System.Globalization;
using System.Numerics;
using System.Text.Json;
using RealmPortal.Contracts;
namespace RealmPortal.Dummy;

public sealed partial class DummyEngine : IPortalTrade
{
    private sealed class MarketListing
    {
        public required TradeListing Listing;
        public required TradeAsset Asset;
        public required string SellerId;
        public string? BuyerId;
        public string? Receiver;
        public CharacterInfo? Character;
    }
    private readonly Dictionary<string, MarketListing> market = [];
    private readonly Dictionary<string, (string Payload, string Listing)> marketRequests = [];
    private readonly Dictionary<string, TradePolicy> marketPolicies = [];
    private readonly Dictionary<string, string> itemOwners = [];
    private bool marketSeeded;
    private void Market(PortalActor actor, string realm)
    {
        State(actor); if (actor.SecurityOnly) throw new DemoException("Előbb fejezd be a TOTP párosítását.", 403);
        if (!settings.Realms.Any(x => x.Id == realm && x.Enabled)) throw new DemoException("A realm nem elérhető.", 404);
        if (!marketSeeded)
        {
            marketSeeded = true;
            foreach (var offer in DemoSeed.Offers().Where(x => x.Kind != "item" || x.Quality == 4 && x.Tradable))
            {
                var quantity = offer.Kind == "gold" ? (TradeRules.Amount(offer.Quantity) * 10000).ToString() : offer.Quantity;
                market[offer.Id] = new() { Listing = new(offer.Id, offer.RealmId, offer.Kind, offer.Name, offer.Seller, quantity, offer.Price, settings.TradeFee, "active", 1, Now.AddHours(settings.ListingHours), false, false, null),
                    Asset = new(offer.Id, "seed-" + offer.Id, offer.Kind, offer.Name, quantity, "seed-1", true, "", ItemId: null, Quality: offer.Kind == "item" ? 4 : 0, Details: offer.Manifest.Length>0?offer.Manifest:[offer.Detail]), SellerId = offer.SellerAccountId };
                if(offer.Kind=="character")
                {
                    var original=DemoSeed.Characters()[0] with{Id="seed-"+offer.Id,AccountId=offer.SellerAccountId,Name=offer.Name};
                    characters.Add(original with{AccountId="dummy-escrow"});market[offer.Id].Character=original;
                }
            }
        }
        foreach (var row in market.Values.Where(x => x.Listing.Status == "active" && x.Listing.ExpiresAt <= Now).ToArray()) Restore(row);
    }
    private TradePolicy MarketPolicy(string realm) => (marketPolicies.GetValueOrDefault(realm) ?? new(realm)) with { Fee = settings.TradeFee, ListingHours = settings.ListingHours, Revision = settings.Revision };
    private TradeListing Listing(MarketListing row, PortalActor actor) => row.Listing with { Owned = row.SellerId == actor.AccountId, Purchased = row.BuyerId == actor.AccountId };
    private TradeDetail Detail(MarketListing row, PortalActor actor)
    {
        var owned = row.SellerId == actor.AccountId; var purchased = row.BuyerId == actor.AccountId;
        if (!owned && !purchased && !actor.IsAdmin && row.Listing.Status != "active") throw new DemoException("A hirdetés nem található.", 404);
        return new(Listing(row, actor), row.Asset.Details ?? [], row.Asset.CharacterId, owned || purchased || actor.IsAdmin ? row.Receiver : null, "Dummy piactér: a művelet mintaadatokon teljesült.", !owned && row.Listing.Status == "active" && TradeRules.Enabled(MarketPolicy(row.Listing.Realm), row.Listing.Kind), (owned || actor.IsAdmin) && row.Listing.Status == "active");
    }
    private MarketListing Find(string id) => market.GetValueOrDefault(id) ?? throw new DemoException("A hirdetés nem található.", 404);
    private bool Repeated(PortalActor actor, string id, object payload, out MarketListing? row)
    {
        TradeRules.Request(id); row = null;
        if (!marketRequests.TryGetValue(actor.AccountId + ":" + id, out var previous)) return false;
        if (previous.Payload != JsonSerializer.Serialize(payload)) throw new DemoException("Azonos kérésazonosítóhoz eltérő tartalom tartozik.", 409);
        row = Find(previous.Listing); return true;
    }
    private void Remember(PortalActor actor, string id, object payload, string listing) => marketRequests.Add(actor.AccountId + ":" + id, (JsonSerializer.Serialize(payload), listing));
    public Task<TradePage> GetTradeAsync(PortalActor actor, TradeQuery query, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested(); lock (gate)
        {
            TradeRules.Query(query); Market(actor, query.Realm); if (query.Scope == "admin") Admin(actor);
            var rows = market.Values.Where(x => x.Listing.Realm == query.Realm && (query.Scope switch { "mine" => x.SellerId == actor.AccountId, "purchases" => x.BuyerId == actor.AccountId, "admin" => true, _ => x.Listing.Status == "active" }));
            if (query.Kind != "all") rows = rows.Where(x => x.Listing.Kind == query.Kind);
            if (query.Status != "all") rows = rows.Where(x => x.Listing.Status == query.Status);
            rows = rows.Where(x => (x.Listing.Name + " " + x.Listing.Seller).Contains(query.Search.Trim(), StringComparison.OrdinalIgnoreCase) || x.Listing.Id == query.Search.Trim());
            rows = query.Sort switch { "price-asc" => rows.OrderBy(x => TradeRules.Amount(TradeRules.Sum(x.Listing.Price,x.Listing.Fee))).ThenBy(x => x.Listing.Id), "price-desc" => rows.OrderByDescending(x => TradeRules.Amount(TradeRules.Sum(x.Listing.Price,x.Listing.Fee))).ThenBy(x => x.Listing.Id), "name" => rows.OrderBy(x => x.Listing.Name), _ => rows.OrderByDescending(x => x.Listing.ExpiresAt).ThenBy(x => x.Listing.Id) };
            var values = rows.ToArray(); var pages = Math.Max(1, (values.Length + query.PageSize - 1) / query.PageSize); var page = Math.Min(query.Page, pages);
            return Task.FromResult(new TradePage(values.Skip((page - 1) * query.PageSize).Take(query.PageSize).Select(x => Listing(x, actor)).ToArray(), values.Length, page, query.PageSize, pages, TradeRules.DummyAvailable));
        }
    }
    private TradeAsset[] Assets(PortalActor actor, string realm, string character)
    {
        var c = Character(actor, character); if (c.RealmId != realm || c.IsBot) throw new DemoException("A karakter nem található.", 404);
        var reference = "dummy-item-" + c.Id; if (!itemOwners.ContainsKey(reference)) itemOwners[reference] = c.Id;
        var details = new[] { "Epic · BoE", "Enchant: +40 Attack Power", "Socket: Bold Cardinal Ruby", "Random property: unchanged", "Durability: 80/100", "Dummy item instance · " + reference };
        var result = new List<TradeAsset>(); var reason = c.Online ? "A karakternek ki kell lépnie a világból." : "";
        foreach(var owned in itemOwners.Where(x=>x.Value==c.Id))result.Add(new(owned.Key, c.Id, "item", "Wodin's Lucky Necklace", "1", c.Revision + ":" + owned.Key, !c.Online, reason, c.Online, "50452", 4, [..details[..^1],"Dummy item instance · "+owned.Key]));
        var copper = (decimal.Parse(c.Gold, CultureInfo.InvariantCulture) * 10000).ToString("0", CultureInfo.InvariantCulture);
        if (TradeRules.Amount(copper) > 0) result.Add(new("gold:" + c.Id, c.Id, "gold", "Gold", copper, c.Revision + ":" + copper, !c.Online, reason, c.Online, Details: ["Gold · " + c.Gold]));
        result.Add(new("character:" + c.Id, c.Id, "character", c.Name, "1", c.Revision.ToString(), !c.Online, reason, c.Online, Details: [c.Level + " · " + c.ClassKey + " · " + c.Spec, "Equipment, inventory, bank, gold, professions, recipes, achievements", "Account, password, email, TOTP, SHARD and GM rights remain with the seller."])); return result.ToArray();
    }
    public Task<TradeAssets> GetTradeAssetsAsync(PortalActor actor, string realm, string character, CancellationToken token = default)
    { token.ThrowIfCancellationRequested(); lock (gate) { Market(actor, realm); return Task.FromResult(new TradeAssets(TradeRules.DummyAvailable, Assets(actor, realm, character))); } }
    public Task<TradeDetail> GetTradeDetailAsync(PortalActor actor, string id, CancellationToken token = default)
    { token.ThrowIfCancellationRequested(); lock (gate) { var row = FindAfterSeed(actor, id); return Task.FromResult(Detail(row, actor)); } }
    private MarketListing FindAfterSeed(PortalActor actor, string id) { State(actor); if (!marketSeeded) Market(actor, "lady"); var row = Find(id); Market(actor, row.Listing.Realm); return row; }
    public Task<TradeDetail> CreateTradeAsync(PortalActor actor, CreateTradeRequest request, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested(); lock (gate)
        {
            Market(actor, request.Realm); if (Repeated(actor, request.RequestId, request, out var old)) return Task.FromResult(Detail(old!, actor));
            var c = Character(actor, request.CharacterId); var asset = Assets(actor, request.Realm, c.Id).SingleOrDefault(x => x.Reference == request.Asset) ?? throw new DemoException("A jószág nem található.", 404);
            TradeRules.Asset(asset, request.AssetRevision); var policy = MarketPolicy(request.Realm);
            if (policy.Revision != request.PolicyRevision || !TradeRules.Enabled(policy, asset.Kind)) throw new DemoException("A Trade beállítása megváltozott. Frissítsd az oldalt.", 409);
            var price = TradeRules.Amount(request.Price, true).ToString();
            if (market.Values.Any(x => x.Listing.Status == "active" && x.Asset.Reference == asset.Reference)) throw new DemoException("A jószág már letétben van.", 409);
            if (asset.Kind == "gold") { var amount = TradeRules.Amount(request.Quantity ?? asset.Quantity, true); if (amount > TradeRules.Amount(asset.Quantity)) throw new DemoException("Nincs elegendő gold.", 409); asset = asset with { Quantity = amount.ToString() }; Replace(c with { Gold = ((decimal)(TradeRules.Amount(Assets(actor, request.Realm, c.Id).Single(x => x.Kind == "gold").Quantity) - amount) / 10000).ToString(CultureInfo.InvariantCulture), Revision = c.Revision + 1 }); }
            else if (asset.Kind == "character") Replace(c with { AccountId = "dummy-escrow", Revision = c.Revision + 1 });
            else itemOwners[asset.Reference] = "dummy-escrow";
            var id = Guid.NewGuid().ToString("N"); var row = new MarketListing { Listing = new(id, request.Realm, asset.Kind, asset.Name, actor.Name, asset.Quantity, price, policy.Fee, "active", 1, Now.AddHours(policy.ListingHours), true, false, asset.ItemId), Asset = asset, SellerId = actor.AccountId, Character = c };
            market.Add(id, row); Remember(actor, request.RequestId, request, id); audit.Add(new(actor.Name, "Trade:reserve", "", id, Now)); return Task.FromResult(Detail(row, actor));
        }
    }
    public Task<TradeDetail> BuyTradeAsync(PortalActor actor, BuyTradeRequest request, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested(); lock (gate)
        {
            var row = FindAfterSeed(actor, request.ListingId); if (Repeated(actor, request.RequestId, request, out var old)) return Task.FromResult(Detail(old!, actor));
            if (!Detail(row, actor).CanBuy || row.Listing.Revision != request.Revision) throw new DemoException("A hirdetés már nem vásárolható meg.", 409);
            CharacterInfo? receiver = row.Listing.Kind == "character" ? null : Character(actor, request.CharacterId);
            if (receiver is not null && (receiver.Online || receiver.RealmId != row.Listing.Realm)) throw new DemoException("A célkarakternek ki kell lépnie a világból.", 409);
            if (row.Listing.Kind == "character" && characters.Count(x => x.AccountId == actor.AccountId && x.RealmId == row.Listing.Realm) >= 10) throw new DemoException("Nincs szabad karakterhely.", 409);
            var buyer = State(actor); var total = TradeRules.Amount(TradeRules.Sum(row.Listing.Price, row.Listing.Fee)); if (buyer.Total - Held(buyer) < total) throw new DemoException("Nincs elegendő elérhető SHARD.", 409);
            var sellerActor = new PortalActor("family-auth", row.SellerId, row.Listing.Seller, false); var seller = State(sellerActor);
            if (row.Listing.Kind == "gold" && receiver is not null) Replace(receiver with { Gold = (decimal.Parse(receiver.Gold, CultureInfo.InvariantCulture) + (decimal)TradeRules.Amount(row.Asset.Quantity) / 10000).ToString(CultureInfo.InvariantCulture), Revision = receiver.Revision + 1 });
            if (row.Listing.Kind == "character" && row.Character is {} character) Replace(character with { AccountId = actor.AccountId, Revision = character.Revision + 2 });
            if (row.Listing.Kind == "item") itemOwners[row.Asset.Reference] = receiver!.Id;
            Credit(buyer, "Trade · " + row.Listing.Name, -total, "TRADE-" + row.Listing.Id); Credit(seller, "Trade · " + row.Listing.Name, TradeRules.Amount(row.Listing.Price), "TRADE-" + row.Listing.Id);
            row.BuyerId = actor.AccountId; row.Receiver = request.CharacterId; row.Listing = row.Listing with { Status = "sold", Revision = row.Listing.Revision + 1 };
            Remember(actor, request.RequestId, request, row.Listing.Id); audit.Add(new(actor.Name, "Trade:deliver", "", row.Listing.Id, Now)); return Task.FromResult(Detail(row, actor));
        }
    }
    private void ResetTrade(PortalActor actor)
    {foreach(var row in market.Values.Where(x=>x.SellerId==actor.AccountId&&x.Listing.Id.Length==32&&x.Listing.Status=="active").ToArray())Restore(row);}
    private void Restore(MarketListing row)
    {
        if (row.Character is {} original)
        {
            var current = characters.Single(x => x.Id == original.Id);
            if (row.Listing.Kind == "gold") Replace(current with { Gold = (decimal.Parse(current.Gold, CultureInfo.InvariantCulture) + (decimal)TradeRules.Amount(row.Asset.Quantity) / 10000).ToString(CultureInfo.InvariantCulture), Revision = current.Revision + 1 });
            else if (row.Listing.Kind == "character") Replace(current with { AccountId = row.SellerId, Revision = current.Revision + 1 });
            else itemOwners[row.Asset.Reference] = original.Id;
        }
        row.Listing = row.Listing with { Status = "returned", Revision = row.Listing.Revision + 1 };
    }
    public Task<TradeDetail> ReturnTradeAsync(PortalActor actor, ReturnTradeRequest request, CancellationToken token = default)
    { token.ThrowIfCancellationRequested(); lock (gate) { var row = FindAfterSeed(actor, request.ListingId); if (Repeated(actor, request.RequestId, request, out var old)) return Task.FromResult(Detail(old!, actor)); if (!Detail(row, actor).CanReturn || row.Listing.Revision != request.Revision) throw new DemoException("A hirdetés állapota megváltozott.", 409); Restore(row); Remember(actor, request.RequestId, request, row.Listing.Id); audit.Add(new(actor.Name, "Trade:return", "", row.Listing.Id, Now)); return Task.FromResult(Detail(row, actor)); } }
    public Task<TradePolicy> GetTradePolicyAsync(PortalActor actor, string realm, CancellationToken token = default)
    { token.ThrowIfCancellationRequested(); lock (gate) { Market(actor, realm); return Task.FromResult(MarketPolicy(realm)); } }
    public Task<TradePolicy> SaveTradePolicyAsync(PortalActor actor, TradePolicyRequest request, CancellationToken token = default)
    { token.ThrowIfCancellationRequested(); lock (gate) { Market(actor, request.Policy.Realm); Admin(actor); TradeRules.Policy(request.Policy); if (request.ExpectedRevision != settings.Revision) throw new DemoException("A beállítás megváltozott. Frissítsd az oldalt.", 409); settings = settings with { TradeFee = request.Policy.Fee, ListingHours = request.Policy.ListingHours, Revision = settings.Revision + 1 }; marketPolicies[request.Policy.Realm] = request.Policy; return Task.FromResult(MarketPolicy(request.Policy.Realm)); } }
}
