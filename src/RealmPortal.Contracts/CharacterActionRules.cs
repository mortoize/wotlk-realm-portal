namespace RealmPortal.Contracts;

/// <summary>Shared prerequisites; a preview never replaces a fresh server-side check.</summary>
public static class CharacterActionRules
{
    public static string? BlockReason(string action, CharacterInfo? character, string? fastForwardMode = null)
    {
        if (action == "ff" && fastForwardMode == "prepare") return null;
        if (character is null) return "Válassz pontos karaktert.";
        if (action == "ff" && character.IsBot) return "Botkarakterre FastForward nem indítható.";
        if(action is "profession" or "recipes"&&character.IsBot)return "Botkarakterre profession szolgáltatás nem indítható.";
        if(action is "profession" or "recipes"&&character.PendingServiceFlags!=0)return "A karakteren már várakozik karakterváltoztatás. Előbb fejezd be a játékban.";
        if ((action is "unstuck" or "rename" or "customize" or "race" or "faction" || action == "ff") && character.Online)
            return "Ehhez a művelethez a karakternek ki kell lépnie a világból.";
        if (action == "kick" && !character.Online) return "Ehhez a művelethez a karakternek a világban kell lennie.";
        if (action == "revive" && (!character.IsDead || character.ResurrectionPending))
            return character.ResurrectionPending ? "A feltámasztás a következő belépéskor teljesül." : "A karakter életben van.";
        return null;
    }

    public static void Validate(string action, CharacterInfo? character, string? fastForwardMode = null)
    {
        if (BlockReason(action, character, fastForwardMode) is { } reason) throw new DemoException(reason, 409);
    }
}
