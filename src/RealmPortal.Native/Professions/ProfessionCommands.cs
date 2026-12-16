using System.Globalization;
using System.Text.RegularExpressions;
using RealmPortal.Contracts;
namespace RealmPortal.Native.Professions;

public static partial class ProfessionCommands
{
    [GeneratedRegex(@"\A[A-Za-z0-9_.:-]{1,96}\z",RegexOptions.CultureInvariant)]
    private static partial Regex RequestPattern();
    [GeneratedRegex(@"\A[a-fA-F0-9]{64}\z",RegexOptions.CultureInvariant)]
    private static partial Regex HashPattern();
    public static string RequestId(string value)=>value is not null&&RequestPattern().IsMatch(value)?value:throw new DemoException("Érvénytelen műveletazonosító.");
    public static bool Hash(string value)=>value is not null&&HashPattern().IsMatch(value);
    public static string Submit(string operation,uint guid,uint owner,ProfessionOptions profile,ProfessionDefinition profession,
        bool preview,string? requestId=null,string? planHash=null)
    {
        if(operation is not ("boost" or "recipes-all")||guid==0||owner==0||profile.Rank!=450||
           ProfessionPolicyRules.Canonical(profile.Key)!=profession.Key||profession.SkillId<=0||
           profile.Recipes is not ("trainer" or "all")||operation=="recipes-all"&&profile.Recipes!="all"||
           profile.Specialization is {Length:>0} specialization&&!profession.Specializations.Contains(specialization,StringComparer.Ordinal))
            throw new DemoException("Érvénytelen profession profil.");
        var command="profession "+(preview?"preview ":"")+operation+" "+guid.ToString(CultureInfo.InvariantCulture)+
            " --profession "+profession.SkillId.ToString(CultureInfo.InvariantCulture);
        if(operation=="boost")command+=" --recipes "+profile.Recipes;
        if(!string.IsNullOrEmpty(profile.Specialization))command+=" --specialization "+profile.Specialization;
        command+=" --account "+owner.ToString(CultureInfo.InvariantCulture);
        if(!preview)
        {
            if(planHash is null||!Hash(planHash))throw new DemoException("Érvénytelen profession terv.");
            command+=" --plan-hash "+planHash+" --request-id "+RequestId(requestId!);
        }
        return command+" --format json";
    }
    public static string Inspect(string requestId,bool cancel=false)=>"profession "+(cancel?"cancel":"status")+" --request-id "+RequestId(requestId)+" --format json";
}
