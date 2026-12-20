namespace RealmPortal.Web.Services;

public static class MigrationPresentation
{
    public static string Status(string status) => status switch { "preview" => "Megerősítésre vár", "review-pending" => "Adminvizsgálatra vár", "approved" => "Elfogadva · végrehajtásra vár", "rejected" => "Elutasítva", "cancelled" => "Visszavonva", _ => "Ellenőrzésre vár" };
    public static string Section(string key) => key switch { "equipment" => "Equipment", "inventory" => "Inventory", "bank" => "Personal bank", "keyring" => "Keyring", "completed-quests" => "Completed quests", "active-quests" => "Active quests", "achievements" => "Achievements", "combat-pets" => "Combat pets", "companions" => "Companions", "mounts" => "Mounts", "skills" => "Skills", "spells" => "Spells", "professions" => "Professions", "talents" => "Talents / Glyphs", "level" => "Level", "race" => "Race", "class" => "Class", "gender" => "Gender", _ => key };
}
