using RealmPortal.Contracts;
namespace RealmPortal.Dummy;

public static class DemoSeed
{
    public static CharacterInfo[] Characters() => [.. CoreCharacters(), .. ArmoryResidents(), new("demo-bot","103","lady","Clockworkbot","mage",80,"Frost",false,"Dalaran","Stormwind","Dalaran","0",[],IsBot:true)];
    private static CharacterInfo[] CoreCharacters() => [
     new("p1","101","lady","Testpal","paladin",80,"Protection",false,"Goldshire · Hearthstone","Stormwind","Goldshire","2500",[new("alchemy","Alchemy",450,2),new("mining","Mining",450,1),new("cooking","Cooking",300,1,true)]),
  new("m1","101","lady","Frostbyte","mage",70,"Fire",true,"Dalaran · Hearthstone","Stormwind","Dalaran","800",[new("enchanting","Enchanting",300,1),new("tailoring","Tailoring",375,2)]),
  new("a1","101","test","Aurielle","paladin",60,"Holy",false,null,"Exodar","Azure Watch","120",[new("blacksmith","Blacksmithing",200,1)]),
  new("f1","102","lady","Familyhero","warrior",80,"Fury",false,"Stormwind · Hearthstone","Stormwind","Stormwind","1000",[])
    ];
    private static IEnumerable<CharacterInfo> ArmoryResidents()
    {
        string[] names = ["Aeloria", "Borin", "Celestine", "Draugr", "Emberlyn", "Fenrath", "Galen", "Harrow", "Ilyria", "Jorund", "Kaelora", "Lothariel"];
        var classes = CatalogRules.Classes.Keys.ToArray();
        for (var i = 0; i < 72; i++) { var key = classes[i % classes.Length]; yield return new("demo-" + (i + 1).ToString("D3"), "103", i % 3 == 0 ? "test" : "lady", names[i % names.Length] + (i / names.Length + 1), key, i % 5 == 0 ? 20 + i % 60 : 80, CatalogRules.Specs[key][i % CatalogRules.Specs[key].Length], i % 7 == 0, "Dalaran", "Stormwind", "Dalaran", "0", []); }
    }
    public static ProductInfo[] Products() => RawProducts().Select(p => p with { AppearanceItemId = p.Category switch { "weapon" => p.Slot == "Egykezes" ? 40402 : 40384, "armor" => p.Id == "D07" ? 40571 : p.Id == "D09" ? 40700 : p.Id == "D13" ? 40573 : 40579, _ => 0 } }).ToArray();
    private static ProductInfo[] RawProducts() => [
     new("D01","Frostland Greatsword","weapon","Kétkezes",4,232,80,"Pit of Saron · heroic","8",["paladin","warrior","death-knight"]),
  new("D02","Arena Sage Staff","weapon","Kétkezes",4,245,80,"Trial of the Crusader","11",["mage","priest","warlock","druid"]),
  new("D03","Guard Sword","weapon","Egykezes",3,200,80,"Korábbi heroic dungeon","4",["paladin","warrior","rogue"]),
  new("D04","Wanderer Axe","weapon","Egykezes",2,35,30,"Korábbi világ-drop","1",["paladin","warrior","shaman"]),
  new("D05","Ancient Legendary Blade","weapon","Egykezes",5,80,60,"Korábbi raid / questlánc","18",["paladin","warrior","rogue"]),
  new("D06","Champions Bow","weapon","Távolsági",4,258,80,"Trial of the Grand Crusader","15",["hunter","warrior","rogue"]),
  new("D07","Trial Helm","armor","Fej",4,245,80,"Trial of the Crusader","7",["paladin","warrior","death-knight"]),
  new("D08","Guardian Robe","armor","Mellkas",4,226,80,"Ulduar","6",["mage","priest","warlock"]),
  new("D09","Sanctuary Shield","armor","Pajzs",4,232,80,"Halls of Reflection · heroic","7",["paladin","warrior","shaman"]),
  new("D10","Valor Ring","armor","Gyűrű / trinket / nyak",4,245,80,"Trial of the Crusader","6",[]),
  new("D11","Ancient Device","armor","Gyűrű / trinket / nyak",4,239,80,"Ulduar · hard mode","8",[]),
  new("D12","Northern Cloak","armor","Hát",4,213,80,"Naxxramas","4",[]),
  new("D13","Heirloom Shoulders","armor","Váll",7,1,1,"ICC előtt elérhető vendor","5",[]),
  new("D14","Curious Whelpling","pet","Pet",3,null,1,"Korábbi vendor / drop","3",[]),
  new("D15","Little Holiday Companion","pet","Pet",3,null,1,"Korábbi esemény","4",[]),
  new("D16","Ancient Warhorse","mount","Mount",4,null,40,"Korábbi raid / frakció","9",[]),
  new("D17","Wanderer Gryphon","mount","Mount",3,null,60,"ICC előtt elérhető vendor","6",[]),
  new("X01","ICC-ből származó fegyver","weapon","Kétkezes",4,264,80,"ICC","20",[],false),
  new("X02","Táska · nem Store-kategória","bag","Táska",3,200,80,"Egyéb","2",[],false)
    ];
    public static TradeOffer[] Offers() => [
     new("T01","lady","item","Armored Wristguard","MintaKovács","102","1","5","Epic BoE tárgypéldány, enchant/gem állapotával.",[]),
  new("T02","lady","item","Masterwork Recipe","MintaMester","102","1","4","Epic receptitem; nem a Store recepttanulási szolgáltatása.",[]),
  new("T03","lady","item","Polished Gem","MintaÉkszerész","102","3","3","Három Epic gem egyetlen rögzített csomagban.",[]),
  new("T04","lady","item","Tradable ICC Item","MintaRaider","102","1","16","A Trade nem kap Pre-ICC plafont; a konkrét példány átadhatósága kötelező.",[]),
  new("T05","lady","gold","1000 gold","MintaKereskedő","102","1000","2","10 000 000 copper; natív goldletét kell.",[]),
  new("T06","lady","character","Demo Sellers Paladin","MintaEladó","102","1","28","80 · Paladin · Protection / Holy. Teljes karakter minden saját tartalmával.",["Felszerelés, táskák, inventory és saját bank — minden minőség, kötött tárgyakkal együtt.","Saját gold és karaktervaluták.","Szint, talent/spec, spellek, szakmák, receptek, reputáció és achievementek.","Tanult mountok, companion és combat petek.","Rendezett levelezés és mellékletek; függő COD/aukció/zárolás előbb rendezendő.","Nem része: WotLK account, jelszó, email, MFA, SHARD-wallet, adminjog, más karakter és guildbank."]),
  new("TX1","lady","item","Rare tesztadat","Minta","102","1","1","",[],3),
  new("TX2","lady","item","Kötött Epic tesztadat","Minta","102","1","1","",[],4,false)
    ];
    public static AdminSettings Settings() => new([new("lady", "Lady Vajs’ir", "worldserver", 7878, true), new("test", "Tesztvilág", "test-worldserver", 7878, true)], new() { ["ff"] = "12", ["rename"] = "3", ["customize"] = "4", ["dm"] = "5", ["pb"] = "5", ["recipeUnit"] = "1", ["professionBase"] = "1" }, new() { ["ff"] = true, ["recipes"] = true, ["profession"] = true, ["rename"] = true, ["customize"] = true, ["dm"] = true, ["pb"] = true, ["transfer"] = true, ["merge"] = true }, [new("dummy", "Dummy", true, "Működő szimuláció"), new("paypal", "PayPal", false, "Kötelező későbbi integráció"), new("stripe", "Stripe", false, "Választható későbbi adapter"), new("mollie", "Mollie", false, "Választható későbbi adapter"), new("barion", "Barion", false, "Választható későbbi adapter"), new("simplepay", "SimplePay", false, "Választható későbbi adapter"), new("revolut", "Revolut", false, "Választható későbbi adapter"), new("viva", "Viva.com", false, "Választható későbbi adapter"), new("adyen", "Adyen", false, "Választható későbbi adapter")], false, "server-day", "0", 48, "dalaran", "{\"schemaVersion\":1,\"kind\":\"theme\",\"id\":\"family-dalaran\",\"extends\":\"dalaran\",\"tokens\":{\"primary\":\"#654586\",\"onPrimary\":\"#ffffff\"}}");
}
