using RealmPortal.Contracts;
namespace RealmPortal.Dummy;

public sealed partial class DummyEngine
{
    private static readonly Dictionary<string, int> ProjectionIndices = DemoSeed.Characters().Select((c, i) => (c.Id, i)).ToDictionary(x => x.Id, x => x.i);
    private static readonly int[] RaceIds = [1, 2, 3, 4, 5, 6, 7, 8, 10, 11];
    private static readonly string[] Races = ["Human", "Orc", "Dwarf", "Night Elf", "Undead", "Tauren", "Gnome", "Troll", "Blood Elf", "Draenei"];
    private static int RaceFor(CharacterInfo c, int index) => c.Id switch { "p1" => 1, "m1" => 1, "a1" => 11, "f1" => 1, _ => (c.ClassKey switch { "paladin" => new[] { 1, 3, 10, 11 }, "druid" => new[] { 4, 6 }, "shaman" => new[] { 2, 6, 8, 11 }, "mage" => new[] { 1, 5, 7, 8, 10, 11 }, "warrior" => new[] { 1, 2, 3, 4, 5, 6, 7, 8, 11 }, "hunter" => new[] { 2, 3, 4, 6, 8, 10, 11 }, "priest" => new[] { 1, 3, 4, 5, 8, 10, 11 }, "warlock" => new[] { 1, 2, 5, 7, 10 }, "rogue" => new[] { 1, 2, 3, 4, 5, 7, 8, 10 }, _ => RaceIds }) is var options ? options[index % options.Length] : 1 };
    private ArmoryHero Project(CharacterInfo c)
    {
        var index = ProjectionIndices.GetValueOrDefault(c.Id);
        var race = Array.IndexOf(RaceIds, RaceFor(c, index));
        return new(c.Id, c.Name, c.RealmId, c.ClassKey, Races[race], new[] { 1, 3, 4, 7, 11 }.Contains(RaceIds[race]) ? "Alliance" : "Horde", c.Level, c.Spec,
            index % 4 == 0 ? "" : new[] { "Dalaran Fellowship", "Northern Lights", "Family Raiders" }[index % 3],
            c.Level == 80 ? 200 + index % 60 : c.Level * 2, 400 + index * 137, index * 117, c.Online,c.IsBot);
    }
    public Task<ArmoryPage> GetArmoryAsync(ArmoryQuery query, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        lock (gate)
        {
            if (query.Page < 1 || !new[] { 10, 25, 50 }.Contains(query.PageSize) || query.MinLevel < 1 || query.MaxLevel > 80 || query.MinLevel > query.MaxLevel || query.Search.Length > 80 || query.Online is not ("all" or "online" or "offline"))
                throw new DemoException("Érvénytelen Armory-szűrés.");
            if (query.Sort is not ("name" or "level" or "ilvl" or "achievements" or "honor" or "realm" or "class" or "faction" or "online")) throw new DemoException("Érvénytelen rendezés.");
            var all = characters.Where(c=>c.AccountId!="dummy-escrow").Select(Project).Where(h => (settings.Policies?.ShowArmoryBots==true||!h.IsBot) && (query.Realm == "all" || h.RealmId == query.Realm) && (query.Class == "all" || h.ClassKey == query.Class) &&
                (query.Online=="all"||h.Online==(query.Online=="online")) && (query.Faction == "all" || h.Faction == query.Faction) && h.Level >= query.MinLevel && h.Level <= query.MaxLevel &&
                (h.Name + " " + h.Guild + " " + h.Race + " " + CatalogRules.Classes[h.ClassKey]).Contains(query.Search.Trim(), StringComparison.OrdinalIgnoreCase)).ToArray();
            Func<ArmoryHero, object> key = query.Sort switch { "level" => h => h.Level, "ilvl" => h => h.AverageItemLevel, "achievements" => h => h.AchievementPoints ?? 0, "honor" => h => h.HonorableKills,"realm"=>h=>settings.Realms.FirstOrDefault(r=>r.Id==h.RealmId)?.Name??h.RealmId,"class"=>h=>CatalogRules.Classes[h.ClassKey],"faction"=>h=>h.Faction,"online"=>h=>h.Online, _ => h => h.Name };
            var ordered = query.Descending ? all.OrderByDescending(key) : all.OrderBy(key);
            var pages = Math.Max(1, (all.Length + query.PageSize - 1) / query.PageSize); var page = Math.Min(query.Page, pages);
            return Task.FromResult(new ArmoryPage(ordered.ThenBy(h => h.Name, StringComparer.Ordinal).ThenBy(h => h.Id, StringComparer.Ordinal).Skip((page - 1) * query.PageSize).Take(query.PageSize).ToArray(), all.Length, page, query.PageSize, pages));
        }
    }
    public Task<ArmoryCharacter?> GetArmoryCharacterAsync(string realm, string id, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested(); lock (gate)
        {
            var c = characters.FirstOrDefault(c => c.Id == id && c.RealmId == realm); if (c is null||c.AccountId=="dummy-escrow"||c.IsBot&&settings.Policies?.ShowArmoryBots!=true) return Task.FromResult<ArmoryCharacter?>(null);
            var hero = Project(c); var index = ProjectionIndices.GetValueOrDefault(c.Id); var classId = c.ClassKey == "druid" ? 11 : Array.IndexOf(CatalogRules.Classes.Keys.ToArray(), c.ClassKey) + 1;
            var gear = ArmoryItems.Equipment(c.ClassKey);
            return Task.FromResult<ArmoryCharacter?>(new(hero, new(RaceIds[Array.IndexOf(Races, hero.Race)], index % 2, classId, 0, 0, 0, 0, 0), gear,
                [new("Health", (c.Level * 231).ToString()), new("Strength", (c.Level * 14).ToString()), new("Agility", (c.Level * 9).ToString()), new("Stamina", (c.Level * 19).ToString()), new("Intellect", (c.Level * 11).ToString()), new("Armor", (c.Level * 205).ToString()), new("Attack Power", (c.Level * 53).ToString()), new("Spell Power", (c.Level * 27).ToString())],
                c.Professions, [new(c.Spec, "0 / 0 / 71", true), new(CatalogRules.Specs[c.ClassKey].First(s => s != c.Spec), "0 / 51 / 20", false)], Now));
        }
    }
    public Task<ItemInfo?> GetItemAsync(string id, CancellationToken token = default) { token.ThrowIfCancellationRequested(); if(id is "lady-50452" or "test-50452")return Task.FromResult<ItemInfo?>(new(id,50452,"Wodin's Lucky Necklace",4,"Neck",1,264,80,"Binds when equipped","Trade","inv_jewelry_necklace_03",50452,[],["Red"],"+40 Attack Power","Dummy Trade instance · Bold Cardinal Ruby · durability 80/100",true)); return Task.FromResult(ArmoryItems.All().FirstOrDefault(i => i.Id == id)); }
}

public static class ArmoryItems
{
    private static readonly (string Name, int Slot, string Category, int Appearance)[] Slots = [
        ("Head",0,"armor",40571),("Neck",1,"jewelry",0),("Shoulder",2,"armor",40573),("Back",14,"armor",0),("Chest",4,"armor",40579),("Shirt",3,"armor",0),("Tabard",18,"armor",0),("Wrist",8,"armor",0),
        ("Hands",9,"armor",40580),("Waist",5,"armor",0),("Legs",6,"armor",40583),("Feet",7,"armor",40592),("Finger 1",10,"jewelry",0),("Finger 2",11,"jewelry",0),("Trinket 1",12,"jewelry",0),("Trinket 2",13,"jewelry",0),("Main Hand",15,"weapon",40402),("Off Hand",16,"shield",40700),("Ranged",17,"weapon",0)];
    public static ItemInfo[] All() => [..Slots.Select((s,i)=>new ItemInfo("A"+(i+1).ToString("D2"),900001+i,"Frostwarden "+s.Name,4,s.Name,s.Slot,213,80,"Binds when equipped","Synthetic Armory fixture",s.Category,s.Appearance,
        [new("Stamina","+87"),new("Strength","+58"),new("Defense Rating","+41")],i%3==0?["Blue","Red"]:[],i%2==0?"Greater Stats":"","Synthetic item and stats; appearance reference is a separate client ItemID.")),
        ..DemoSeed.Products().Where(p=>p.Eligible).Select((p,i)=>new ItemInfo(p.Id,910001+i,p.Name,p.Quality,p.Slot,p.Category=="weapon"?15:4,p.ItemLevel??0,p.RequiredLevel,"Binds when equipped",p.Source,p.Category,
        p.AppearanceItemId,[new("Stamina","+54"),new("Critical Strike Rating","+32")],[],"","Synthetic Store item; no native purchase."))];
    public static EquipmentSlotInfo[] Equipment(string classKey)
    {
        var all = All(); return Slots.Select((s, i) => new EquipmentSlotInfo(s.Slot, s.Name, s.Name is "Shirt" or "Tabard" or "Ranged" ? null : all[i])).ToArray();
    }
}
