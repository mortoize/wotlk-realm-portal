namespace RealmPortal.Contracts;

public sealed record ProfessionPolicy(bool Configured=false,string[]? AllowedProfessions=null,
    string[]? RecipeModes=null,string DefaultRecipeMode="all");
public sealed record ProfessionDefinition(int SkillId,string Key,string Name,bool Primary,int MinimumLevel,
    int TrainerEntries,int AllEntries,string[] Specializations);
public sealed record ProfessionCatalogInfo(string RealmId,bool Ready,string Reason,ProfessionDefinition[] Professions,
    string[] RecipeModes,string DefaultRecipeMode="all");
public sealed record AdminProfessionStatus(ProfessionCatalogInfo Catalog,int ApiVersion,string ModuleVersion,
    string CatalogRevision,bool Enabled,bool DatabaseReady,bool CatalogReady);
public sealed record ProfessionSpellChange(int SpellId,string Name,string Reason="");
public sealed record ProfessionQuoteDetails(string Profession,int BeforeSkill,int AfterSkill,int AfterMax,
    string RecipeMode,string? Specialization,int NewRecipes,ProfessionSpellChange[] Additions,
    ProfessionSpellChange[] Excluded);

public interface IPortalProfessions
{
    Task<AdminProfessionStatus> GetAdminProfessionStatusAsync(PortalActor actor,string realm,CancellationToken token=default);
}

public static class ProfessionPolicyRules
{
    public static string Canonical(string key)=>key switch{"blacksmith"=>"blacksmithing","firstaid"=>"first-aid",_=>key};
    public static string Name(string key)=>CatalogRules.Professions.GetValueOrDefault(key,
        key=="blacksmithing"?"Blacksmithing":key=="first-aid"?"First Aid":key);
    public static string[] Modes(ProfessionPolicy? policy)=>policy?.RecipeModes??["trainer","all"];
    public static void Validate(ProfessionPolicy? policy)
    {
        if(policy is null)return;
        var known=CatalogRules.Professions.Keys.Select(Canonical).ToHashSet(StringComparer.Ordinal);
        if(policy.AllowedProfessions is {} keys&&(keys.Length>14||keys.Distinct().Count()!=keys.Length||keys.Any(k=>!known.Contains(k))))
            throw new DemoException("Érvénytelen profession szabály.");
        var modes=Modes(policy);
        if(modes.Length is <1 or >2||modes.Distinct().Count()!=modes.Length||modes.Any(m=>m is not ("trainer" or "all"))||!modes.Contains(policy.DefaultRecipeMode))
            throw new DemoException("Érvénytelen recipe mód.");
    }
}
