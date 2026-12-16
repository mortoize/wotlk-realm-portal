namespace RealmPortal.Contracts;

public static class CatalogRules
{
    public static readonly Dictionary<string, string> Classes = new() { ["warrior"] = "Warrior", ["paladin"] = "Paladin", ["hunter"] = "Hunter", ["rogue"] = "Rogue", ["priest"] = "Priest", ["death-knight"] = "Death Knight", ["shaman"] = "Shaman", ["mage"] = "Mage", ["warlock"] = "Warlock", ["druid"] = "Druid" };
    public static readonly Dictionary<string, string[]> Specs = new() { ["warrior"] = ["Arms", "Fury", "Protection"], ["paladin"] = ["Holy", "Protection", "Retribution"], ["hunter"] = ["Beast Mastery", "Marksmanship", "Survival"], ["rogue"] = ["Assassination", "Combat", "Subtlety"], ["priest"] = ["Discipline", "Holy", "Shadow"], ["death-knight"] = ["Blood tank", "Frost", "Unholy"], ["shaman"] = ["Elemental", "Enhancement", "Restoration"], ["mage"] = ["Arcane", "Fire", "Frost"], ["warlock"] = ["Affliction", "Demonology", "Destruction"], ["druid"] = ["Balance", "Feral Cat", "Feral Bear", "Restoration"] };
    public static readonly Dictionary<string, string> Professions = new() { ["alchemy"] = "Alchemy", ["blacksmith"] = "Blacksmithing", ["enchanting"] = "Enchanting", ["engineering"] = "Engineering", ["inscription"] = "Inscription", ["jewelcrafting"] = "Jewelcrafting", ["leatherworking"] = "Leatherworking", ["tailoring"] = "Tailoring", ["mining"] = "Mining / Smelting", ["herbalism"] = "Herbalism", ["skinning"] = "Skinning", ["cooking"] = "Cooking", ["firstaid"] = "First Aid", ["fishing"] = "Fishing" };
    public static bool Secondary(string key) => key is "cooking" or "firstaid" or "fishing";
    public static bool Recipeable(string key) => key is not ("herbalism" or "skinning" or "fishing");
    public static string Quality(int value) => value switch { 0 => "Poor", 1 => "Common", 2 => "Uncommon", 3 => "Rare", 4 => "Epic", 5 => "Legendary", 6 => "Artifact", 7 => "Heirloom", _ => "Ismeretlen" };
    public static string Raid(int level) => level switch { 60 => "Molten Core", 70 => "Karazhan", _ => "ICC" };
    public static string Category(string value) => value switch { "weapon" => "Fegyverek", "armor" => "Páncél és kiegészítők", "pet" => "Petek", "mount" => "Mountok", _ => "Minden kategória" };
    public static bool CanUse(ProductInfo p, CharacterInfo c) => c.Level >= p.RequiredLevel && (p.Classes.Length == 0 || p.Classes.Contains(c.ClassKey));
}
