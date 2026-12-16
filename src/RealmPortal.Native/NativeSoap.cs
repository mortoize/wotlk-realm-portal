using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using RealmPortal.Contracts;
namespace RealmPortal.Native;

public sealed class NativeSoap(HttpClient client)
{
    public async Task<string> Execute(Uri endpoint,string username,string password,string command,CancellationToken token=default)
    {
        XNamespace soap="http://schemas.xmlsoap.org/soap/envelope/",ac="urn:AC";
        var envelope=new XElement(soap+"Envelope",new XAttribute(XNamespace.Xmlns+"soap",soap),new XAttribute(XNamespace.Xmlns+"ac",ac),new XElement(soap+"Body",new XElement(ac+"executeCommand",new XElement("command",command))));
        using var request=new HttpRequestMessage(HttpMethod.Post,endpoint){Content=new StringContent(envelope.ToString(SaveOptions.DisableFormatting),Encoding.UTF8,"text/xml")};
        request.Headers.Authorization=new AuthenticationHeaderValue("Basic",Convert.ToBase64String(Encoding.UTF8.GetBytes(username+":"+password)));
        request.Headers.TryAddWithoutValidation("SOAPAction","urn:AC#executeCommand");
        using var response=await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,token);
        if(response.StatusCode is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden)throw new DemoException("A realm hitelesítése sikertelen. Ellenőrizd a kapcsolat beállításait.",503);
        if(!response.IsSuccessStatusCode && response.StatusCode!=System.Net.HttpStatusCode.InternalServerError)response.EnsureSuccessStatusCode();
        await using var stream=await response.Content.ReadAsStreamAsync(token);
        using var reader=XmlReader.Create(stream,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=2_000_000,Async=true});
        var xml=await XDocument.LoadAsync(reader,LoadOptions.None,token);
        if(xml.Descendants().Any(e=>e.Name.LocalName=="Fault"))throw new DemoException("A realm elutasította a műveletet. Ellenőrizd a célt és a jogosultságot.",422);
        response.EnsureSuccessStatusCode();
        return xml.Descendants().FirstOrDefault(e=>e.Name.LocalName=="result")?.Value??throw new HttpRequestException("SOAP result missing.");
    }
}

public static class NativeAdminCommands
{
    public static string FastForwardResult(string status)=>status switch
    {
        "unknown"=>"A művelet eredménye ellenőrzést igényel; ne indítsd új azonosítóval.",
        "completed"=>"A FastForward művelet befejeződött.",
        "cancelled" or "failed"=>"A FastForward művelet nem teljesült.",
        "expired"=>"A FastForward művelet lejárt.",
        _=>"A FastForward feldolgozása még folyamatban van."
    };

    public static string CharacterName(string name)=>name is not null&&Regex.IsMatch(name,@"\A\p{L}{2,12}\z",RegexOptions.CultureInvariant)?name:throw new DemoException("Érvénytelen karakternév.");
    public static string RequestKey(string id)=>id is not null&&Regex.IsMatch(id,@"\A[A-Za-z0-9_-]{8,100}\z",RegexOptions.CultureInvariant)?id:throw new DemoException("Érvénytelen műveletazonosító.");
    public static string FastForwardRequestKey(string id)=>id is not null&&id.Length is >=1 and <=64&&Regex.IsMatch(id,@"\A[A-Za-z0-9_-]+\z",RegexOptions.CultureInvariant)&&id.Any(c=>c is <'0' or >'9')?id:throw new DemoException("Érvénytelen FastForward műveletazonosító.");
    public static string FastForwardReference(string id,bool job=false)
    {
        if(job)return uint.TryParse(id,NumberStyles.None,CultureInfo.InvariantCulture,out var number)&&number>0?"--job-id "+number.ToString(CultureInfo.InvariantCulture):throw new DemoException("Érvénytelen FastForward jobazonosító.");
        if(id is null||id.Length is <1 or >64||!Regex.IsMatch(id,@"\A[A-Za-z0-9_-]+\z",RegexOptions.CultureInvariant))throw new DemoException("Érvénytelen FastForward műveletazonosító.");
        return "--request-id "+id;
    }
    public static string Action(string action,string name,int level=80,string? capital=null)=>action switch
    {
        "rename"=>"character rename "+CharacterName(name),
        "customize"=>"character customize "+CharacterName(name),
        "race"=>"character changerace "+CharacterName(name),
        "faction"=>"character changefaction "+CharacterName(name),
        "level" when level is >=1 and <=80=>"character level "+CharacterName(name)+" "+level.ToString(CultureInfo.InvariantCulture),
        "kick"=>"kick "+CharacterName(name)+" Portal admin action",
        "revive"=>"revive "+CharacterName(name),
        "unstuck" when capital is null=>"unstuck "+CharacterName(name)+" inn",
        "unstuck" when new[]{"Stormwind","Ironforge","Darnassus","Orgrimmar","Undercity","ThunderBluff","SilvermoonCity","TheExodar"}.Contains(capital)=>"tele name "+CharacterName(name)+" "+capital,
        _=>throw new DemoException("Nem támogatott karakterművelet.")
    };
    public static string FastForward(string name,FastForwardOptions f,bool preview,string requestId)
    {
        if(f.ClassKey is null||!CatalogRules.Specs.TryGetValue(f.ClassKey,out var specs)||!specs.Contains(f.Spec)||f.Level is not (60 or 70 or 80)||f.Gear is not ("normal" or "heroic" or "pre-raid")||f.Level==60&&f.Gear=="heroic"||f.ClassKey=="death-knight"&&f.Level<60||f.Mode is not ("apply" or "prepare"))throw new DemoException("Érvénytelen FastForward-profil.");
        var spec=f.Spec switch{"Blood tank"=>"blood","Feral Cat"=>"cat","Feral Bear"=>"bear",_=>f.Spec.ToLowerInvariant().Replace(' ','-')};
        var role=spec is "protection" or "blood" or "bear"?"tank":spec is "holy" or "restoration" or "discipline"?"heal":"dd";
        var target=f.Mode=="prepare"?WotlkCredentials.AccountName(name):CharacterName(name);
        var verb=preview?"preview":f.Mode=="prepare"?"reserve":"apply";
        var command=$"ff {verb} {target}"+(f.Mode=="prepare"?" --class "+f.ClassKey:"")+$" --level {f.Level.ToString(CultureInfo.InvariantCulture)} --gear {f.Gear} --role {role} --spec {spec}";
        if(f.Gear=="pre-raid")command+=" --raid "+(f.Level==60?"molten-core":f.Level==70?"karazhan":"icc");
        if(!preview)command+=" --request-id "+FastForwardRequestKey(requestId);
        return command+" --format json";
    }
}
