using System.Numerics;
using RealmPortal.Contracts;
namespace RealmPortal.Dummy;

public sealed partial class DummyEngine:IPortalProfessions
{
    private static readonly ProfessionDefinition[] ProfessionDefinitions=CatalogRules.Professions.Select(pair=>
    {
        var key=ProfessionPolicyRules.Canonical(pair.Key);
        var (id,min,specs)=key switch
        {
            "first-aid"=>(129,35,Array.Empty<string>()),"blacksmithing"=>(164,60,new[]{"armorsmith","weaponsmith","swordsmith","hammersmith","axesmith"}),
            "leatherworking"=>(165,65,new[]{"dragonscale","elemental","tribal"}),"alchemy"=>(171,65,new[]{"potion","elixir","transmutation"}),
            "herbalism"=>(182,55,Array.Empty<string>()),"cooking"=>(185,0,Array.Empty<string>()),"mining"=>(186,55,Array.Empty<string>()),
            "tailoring"=>(197,65,new[]{"mooncloth","spellfire","shadoweave"}),"engineering"=>(202,65,new[]{"gnomish","goblin"}),
            "enchanting"=>(333,65,Array.Empty<string>()),"fishing"=>(356,10,Array.Empty<string>()),"skinning"=>(393,55,Array.Empty<string>()),
            "jewelcrafting"=>(755,60,Array.Empty<string>()),_=>(773,65,Array.Empty<string>())
        };
        var count=key is "herbalism" or "skinning"?0:key=="fishing"?1:key=="mining"?5:26;
        return new ProfessionDefinition(id,key,pair.Value,!CatalogRules.Secondary(pair.Key),min,Math.Min(6,count),count,specs);
    }).ToArray();
    private ProfessionCatalogInfo DummyProfessionCatalog(string realm,bool admin=false)
    {
        var policy=settings.Professions??new(Configured:true);
        var entries=ProfessionDefinitions.Where(p=>admin||((settings.Policies?.IncludeSecondaryProfessions!=false||p.Primary)&&
            (policy.AllowedProfessions is null||policy.AllowedProfessions.Contains(p.Key)))).ToArray();
        return new(realm,admin||policy.Configured,"",entries,admin?["trainer","all"]:ProfessionPolicyRules.Modes(policy),policy.DefaultRecipeMode);
    }
    public Task<AdminProfessionStatus> GetAdminProfessionStatusAsync(PortalActor actor,string realm,CancellationToken token=default)
    {
        token.ThrowIfCancellationRequested();lock(gate)
        {
            State(actor);Admin(actor);if(!settings.Realms.Any(r=>r.Id==realm))throw new DemoException("A realm nem elérhető.",404);
            return Task.FromResult(new AdminProfessionStatus(DummyProfessionCatalog(realm,true),1,"synthetic-api1","synthetic-catalog",true,true,true));
        }
    }
    private (BigInteger Price,ProfessionQuoteDetails Details) DummyProfessionPreview(CharacterInfo character,string kind,ProfessionOptions profile,bool admin)
    {
        var key=ProfessionPolicyRules.Canonical(profile.Key);
        var catalog=DummyProfessionCatalog(character.RealmId,admin);
        var definition=catalog.Professions.SingleOrDefault(p=>p.Key==key)??throw new DemoException("Ez a profession nem rendelhető.");
        if(profile.Rank!=450||profile.Recipes is not ("trainer" or "all")||kind=="recipes"&&profile.Recipes!="all"||
           !catalog.RecipeModes.Contains(profile.Recipes)||profile.Specialization is {Length:>0} specialization&&!definition.Specializations.Contains(specialization))
            throw new DemoException("Érvénytelen profession profil.");
        if(character.IsBot||character.Level<definition.MinimumLevel)throw new DemoException("A karakter jelenlegi állapota nem engedi ezt a műveletet.",409);
        var own=character.Professions.FirstOrDefault(p=>ProfessionPolicyRules.Canonical(p.Key)==key);
        if(kind=="recipes"&&(own is null||own.Rank!=450||own.MaxRank!=450))throw new DemoException("A recipe csomaghoz meglévő 450/450 Grand Master profession szükséges.",409);
        if(kind=="profession"&&own is null&&definition.Primary&&character.Professions.Count(p=>!p.Secondary)>=2)
            throw new DemoException("Mindkét főszakmahely foglalt; másik szakmát nem törlünk automatikusan.",409);
        var count=profile.Recipes=="trainer"?definition.TrainerEntries:definition.AllEntries;
        var known=Math.Min(own?.KnownRecipes??0,count);var missing=count-known;
        if(missing==0&&(kind=="recipes"||own?.Rank==450))throw new DemoException("A karakter már rendelkezik a kiválasztott csomag tartalmával.",409);
        var additions=Enumerable.Range(known+1,missing).Select(n=>new ProfessionSpellChange(definition.SkillId*1000+n,"Sample recipe "+n+" · "+definition.Name)).ToArray();
        var details=new ProfessionQuoteDetails(definition.Name,own?.Rank??0,450,450,profile.Recipes,profile.Specialization,missing,additions,[]);
        return(admin?BigInteger.Zero:missing*Money(settings.Prices["recipeUnit"])+(kind=="profession"?Money(settings.Prices["professionBase"]):BigInteger.Zero),details);
    }
}
