using System.Globalization;
using System.Numerics;
using System.Text.Json;
using RealmPortal.Contracts;
using RealmPortal.Native.Persistence;
namespace RealmPortal.Native.Professions;

public sealed record NativeProfessionCatalog(int ApiVersion,string ModuleVersion,uint RealmId,bool Enabled,bool DatabaseReady,
    bool CatalogReady,string CatalogRevision,ProfessionDefinition[] Professions)
{
    public bool Ready=>Enabled&&DatabaseReady&&CatalogReady;
    public ProfessionCatalogInfo Public(string realm,AdminSettings settings)
    {
        var policy=settings.Professions??new();
        var allowed=Professions.Where(p=>(settings.Policies?.IncludeSecondaryProfessions!=false||p.Primary)&&
            (policy.AllowedProfessions is null||policy.AllowedProfessions.Contains(p.Key,StringComparer.Ordinal))).ToArray();
        var ready=Ready&&policy.Configured;
        return new(realm,ready,ready?"":policy.Configured?"A profession szolgáltatás most nem érhető el.":"A profession szolgáltatást az admin még nem állította be.",
            allowed,ProfessionPolicyRules.Modes(policy),policy.DefaultRecipeMode);
    }
}
public sealed record ProfessionPlan(uint RealmId,uint CharacterGuid,uint AccountId,ulong Birth,int SkillId,string PlanHash,
    string CatalogRevision,int BeforeSkill,int AfterSkill,int AfterMax,int[] PlannedRecipes,int[] PlannedAbilities,
    int[] PlannedRanks,int[] PlannedSpecializations,ProfessionSpellChange[] Excluded)
{
    public bool HasChanges=>BeforeSkill!=AfterSkill||PlannedRecipes.Length+PlannedAbilities.Length+PlannedRanks.Length+PlannedSpecializations.Length>0;
}
public sealed record ProfessionContext(string Principal,string Operation,ProfessionOptions Profile,ProfessionDefinition Definition,ProfessionPlan Plan);

/// <summary>API1 is the deployed module's contract. No SQL mutation or inferred commit status.</summary>
public static class ProfessionContract
{
    public static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web);
    public static JsonDocument Document(string response)
    {
        var first=response.IndexOf('{');var last=response.LastIndexOf('}');
        if(first<0||last<first||response.Length>2_000_000)throw new InvalidDataException("Invalid profession response.");
        return JsonDocument.Parse(response[first..(last+1)],new(){MaxDepth=32});
    }
    private static JsonElement Field(JsonElement root,string key)=>root.TryGetProperty(key,out var value)?value:throw new InvalidDataException("Incomplete profession response.");
    private static string Text(JsonElement root,string key)=>Field(root,key).ValueKind==JsonValueKind.String?Field(root,key).GetString()!:throw new InvalidDataException("Invalid profession string.");
    private static bool Flag(JsonElement root,string key)=>Field(root,key).ValueKind is JsonValueKind.True or JsonValueKind.False?Field(root,key).GetBoolean():throw new InvalidDataException("Invalid profession flag.");
    private static uint Id(JsonElement root,string key)=>Field(root,key).TryGetUInt32(out var id)&&id>0?id:throw new InvalidDataException("Invalid profession target.");
    private static int Count(JsonElement root,string key)=>Field(root,key).TryGetInt32(out var n)&&n>=0?n:throw new InvalidDataException("Invalid profession count.");
    private static int[] Spells(JsonElement root,string key)
    {
        var field=Field(root,key);
        if(field.ValueKind!=JsonValueKind.Array||field.GetArrayLength()>10000)throw new InvalidDataException("Invalid profession spell list.");
        var values=field.EnumerateArray().Select(v=>v.TryGetInt32(out var n)&&n>0?n:throw new InvalidDataException("Invalid profession spell.")).ToArray();
        if(values.Distinct().Count()!=values.Length)throw new InvalidDataException("Duplicate profession spell.");
        return values;
    }
    public static NativeProfessionCatalog Catalog(JsonElement root,uint realm)
    {
        if(Count(root,"apiVersion")!=1||Id(root,"realmId")!=realm||!Flag(root,"ok")||Text(root,"execution")!="next_human_login"||
           Count(root,"targetSkill")!=450||Flag(root,"botsSupported"))throw new InvalidDataException("Unsupported profession API.");
        var revision=Text(root,"catalogRevision");
        var available=Flag(root,"enabled")&&Flag(root,"databaseReady")&&Flag(root,"catalogReady");
        if(available&&!ProfessionCommands.Hash(revision))throw new InvalidDataException("Invalid profession catalog revision.");
        var entries=Field(root,"professions");if(entries.ValueKind!=JsonValueKind.Array||entries.GetArrayLength()>14)throw new InvalidDataException("Invalid profession catalog.");
        var definitions=entries.EnumerateArray().Select(p=>
        {
            var key=Text(p,"key");var specs=Field(p,"specializations");
            if(!CatalogRules.Professions.Keys.Select(ProfessionPolicyRules.Canonical).Contains(key)||specs.ValueKind!=JsonValueKind.Array||specs.GetArrayLength()>10)
                throw new InvalidDataException("Unsupported profession definition.");
            var values=specs.EnumerateArray().Select(s=>s.GetString()??"").ToArray();
            if(values.Any(s=>s.Length is <1 or >40||s.Any(c=>c is not (>= 'a' and <= 'z')&&c!='-'))||values.Distinct().Count()!=values.Length)
                throw new InvalidDataException("Invalid specialization catalog.");
            var minimum=Count(p,"minimumLevel");if(minimum>80)throw new InvalidDataException("Invalid profession minimum level.");
            var skill=Id(p,"skillId");if(skill>65535)throw new InvalidDataException("Invalid profession skill ID.");
            return new ProfessionDefinition((int)skill,key,ProfessionPolicyRules.Name(key),Flag(p,"primary"),minimum,Count(p,"trainerEntries"),Count(p,"allEntries"),values);
        }).ToArray();
        if(definitions.Select(p=>p.Key).Distinct().Count()!=definitions.Length||definitions.Select(p=>p.SkillId).Distinct().Count()!=definitions.Length)
            throw new InvalidDataException("Duplicate profession catalog.");
        return new(1,Text(root,"moduleVersion"),realm,Flag(root,"enabled"),Flag(root,"databaseReady"),Flag(root,"catalogReady"),revision,definitions);
    }
    public static ProfessionPlan Preview(JsonElement root,uint realm,uint character,uint account,int skill,string catalog)
    {
        if(!Flag(root,"ok"))throw new DemoException("A kiválasztott profession csomag nem alkalmazható erre a karakterre.",409);
        if(Count(root,"apiVersion")!=1||Text(root,"status")!="preview"||Id(root,"realmId")!=realm||Id(root,"characterGuid")!=character||
           Id(root,"accountId")!=account||Id(root,"skillId")!=skill||!Field(root,"birth").TryGetUInt64(out var birth)||birth==0||
           Text(root,"catalogRevision")!=catalog||!ProfessionCommands.Hash(Text(root,"planHash")))
            throw new InvalidDataException("Profession preview target/plan mismatch.");
        var excluded=Field(root,"excluded");
        if(excluded.ValueKind!=JsonValueKind.Array||excluded.GetArrayLength()>10000)throw new InvalidDataException("Invalid profession exclusions.");
        var before=Count(root,"beforeSkill");var after=Count(root,"afterSkill");var max=Count(root,"afterMax");
        if(before>450||after!=450||max!=450)throw new InvalidDataException("Unsupported profession skill target.");
        return new(realm,character,account,birth,skill,Text(root,"planHash"),catalog,before,after,max,Spells(root,"plannedRecipes"),Spells(root,"plannedAbilities"),
            Spells(root,"plannedRanks"),Spells(root,"plannedSpecializations"),excluded.EnumerateArray().Select(p=>new ProfessionSpellChange((int)Id(p,"spellId"),"",Text(p,"reason"))).ToArray());
    }
    public static string Price(string operation,ProfessionPlan plan,IReadOnlyDictionary<string,string> prices)
    {
        if(operation is not ("boost" or "recipes-all"))throw new InvalidDataException("Unsupported profession operation.");
        if(!plan.HasChanges)return "0";
        var unit=BigInteger.Parse(ServicePricing.Amount(prices.GetValueOrDefault("recipeUnit")??"0"),CultureInfo.InvariantCulture);
        var basis=operation=="boost"?BigInteger.Parse(ServicePricing.Amount(prices.GetValueOrDefault("professionBase")??"0"),CultureInfo.InvariantCulture):BigInteger.Zero;
        return ServicePricing.Amount((basis+unit*plan.PlannedRecipes.Length).ToString(CultureInfo.InvariantCulture));
    }
    public static ServiceOutcome Receipt(JsonElement root,PortalServiceOrderRow order,ProfessionContext context)
    {
        ServiceOutcome Unknown()=>new("unknown","A szerver válasza ellenőrzést igényel. A SHARD-foglalás megmaradt.");
        try
        {
            var p=context.Plan;
            if(order.RealmId!=p.RealmId.ToString(CultureInfo.InvariantCulture)||order.CharacterId!=p.CharacterGuid.ToString(CultureInfo.InvariantCulture))return Unknown();
            if(Count(root,"apiVersion")!=1||Id(root,"realmId")!=p.RealmId||Id(root,"characterGuid")!=p.CharacterGuid||Id(root,"accountId")!=p.AccountId||
               Field(root,"birth").GetUInt64()!=p.Birth||Id(root,"skillId")!=p.SkillId||Text(root,"requestId")!=order.NativeRequestId||
               Text(root,"planHash")!=p.PlanHash||Text(root,"catalogRevision")!=p.CatalogRevision||
               !Field(root,"jobId").TryGetUInt64(out var job)||job==0)return Unknown();
            var id=job.ToString(CultureInfo.InvariantCulture);
            if(order.NativeOperationId is {Length:>0} existing&&existing!=id)return Unknown();
            var state=Text(root,"status");var committed=Flag(root,"effectsCommitted");var unused=Flag(root,"unusedProven");
            return state switch
            {
                "completed" when committed&&!unused=>new("completed","A profession szolgáltatás teljesült. A SHARD levonva.",id,false),
                "no_changes" when committed&&!unused=>new("no_changes","Nem volt alkalmazandó változás. Nem történt SHARD-levonás.",id,false),
                "cancelled" or "rejected" or "failed" when unused&&!committed=>new(state=="cancelled"?"cancelled":"failed","A profession szolgáltatás nem teljesült. A SHARD-foglalás felszabadult.",id,false),
                "queued" when !committed&&!unused=>new("queued","A profession szolgáltatás a következő normál játékosbelépésre vár.",id,true),
                "applying" or "reconciling" when !unused=>new(state,"A profession szolgáltatás teljesítése ellenőrzés alatt áll. A SHARD-foglalás megmaradt.",id,false),
                _=>Unknown()
            };
        }
        catch(Exception e)when(e is InvalidDataException or InvalidOperationException or FormatException or OverflowException){return Unknown();}
    }
}
