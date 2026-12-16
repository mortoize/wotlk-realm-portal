using System.Net;
using System.Text;
using System.Xml;
using RealmPortal.Contracts;
using RealmPortal.Native;
using Xunit;
namespace RealmPortal.Native.Tests;

public sealed class NativeAdministrationTests
{
    [Fact]
    public void FastForwardTerminalResultsNeverReportOngoingProcessing()
    {
        Assert.Equal("A FastForward művelet lejárt.",NativeAdminCommands.FastForwardResult("expired"));
        Assert.Equal("A FastForward művelet befejeződött.",NativeAdminCommands.FastForwardResult("completed"));
        foreach(var state in new[]{"cancelled","failed"})Assert.Equal("A FastForward művelet nem teljesült.",NativeAdminCommands.FastForwardResult(state));
        foreach(var state in new[]{"reserved","queued","applying","relocating"})Assert.Equal("A FastForward feldolgozása még folyamatban van.",NativeAdminCommands.FastForwardResult(state));
        Assert.Equal("A művelet eredménye ellenőrzést igényel; ne indítsd új azonosítóval.",NativeAdminCommands.FastForwardResult("unknown"));
    }

    [Theory]
    [InlineData("rename","character rename Mortoize")]
    [InlineData("customize","character customize Mortoize")]
    [InlineData("race","character changerace Mortoize")]
    [InlineData("faction","character changefaction Mortoize")]
    [InlineData("unstuck","unstuck Mortoize inn")]
    [InlineData("level","character level Mortoize 70")]
    [InlineData("revive","revive Mortoize")]
    [InlineData("kick","kick Mortoize Portal admin action")]
    public void CharacterActionsUseOnlyTypedNativeCommands(string action,string expected)
    {Assert.Equal(expected,NativeAdminCommands.Action(action,"Mortoize",70));}

    [Fact]
    public void CharacterCommandsRejectInjectionAndInvalidDestinations()
    {
        foreach(var name in new[]{"Mortoize\nserver shutdown 0","Bad;name","A","abcdefghijklmn"})Assert.Throws<DemoException>(()=>NativeAdminCommands.Action("rename",name));
        Assert.Throws<DemoException>(()=>NativeAdminCommands.Action("level","Mortoize",81));
        Assert.Throws<DemoException>(()=>NativeAdminCommands.Action("level","Mortoize",0));
        Assert.Throws<DemoException>(()=>NativeAdminCommands.Action("unstuck","Mortoize",80,"Stormwind\nserver shutdown"));
        Assert.Throws<DemoException>(()=>NativeAdminCommands.Action("delete","Mortoize"));
        Assert.Equal("tele name Mortoize Stormwind",NativeAdminCommands.Action("unstuck","Mortoize",capital:"Stormwind"));
    }

    [Fact]
    public void FastForwardMapsPrepareAndApplyToNativeProfiles()
    {
        Assert.Equal("ff reserve TITANIC --class hunter --level 70 --gear heroic --role dd --spec beast-mastery --request-id portal-request01 --format json",NativeAdminCommands.FastForward("titanic",new("prepare","hunter",70,"heroic","Beast Mastery"),false,"portal-request01"));
        Assert.Equal("ff preview Mortoize --level 80 --gear pre-raid --role tank --spec blood --raid icc --format json",NativeAdminCommands.FastForward("Mortoize",new("apply","death-knight",80,"pre-raid","Blood tank"),true,"preview01"));
        Assert.Equal("ff apply Testdruid --level 60 --gear pre-raid --role tank --spec bear --raid molten-core --request-id request02 --format json",NativeAdminCommands.FastForward("Testdruid",new("apply","druid",60,"pre-raid","Feral Bear"),false,"request02"));
    }

    [Fact]
    public void FastForwardRejectsUnsupportedProfilesAndRequestInjection()
    {
        foreach(var profile in new[]{new FastForwardOptions("apply","paladin",60,"heroic","Holy"),new("apply","mage",80,"normal","Holy"),new("apply","paladin",81,"normal","Holy"),new("other","paladin",80,"normal","Holy")})Assert.Throws<DemoException>(()=>NativeAdminCommands.FastForward("Testpal",profile,false,"request01"));
        Assert.Throws<DemoException>(()=>NativeAdminCommands.FastForward("Testpal",new("apply","paladin",80,"normal","Holy"),false,"request01\nserver shutdown"));
    }

    [Fact]
    public async Task AdminStateSurvivesReloadWithoutLeakingOrAliasingSecrets()
    {
        var path=Path.Combine(Path.GetTempPath(),"realmportal-state-"+Guid.NewGuid().ToString("N")+".json");
        try
        {
            var options=new NativeOptions{StatePath=path,SecretsKey=new string('a',64),PortalTitle="Test portal",Realms=[new(){Id=1,Host="world",SoapUsername="SOAP"}]};
            var state=new NativePortalState(options);var read=await state.Read(TestContext.Current.CancellationToken);read.Settings.Prices["ff"]="999";
            Assert.Equal("0",(await state.Read(TestContext.Current.CancellationToken)).Settings.Prices["ff"]);
            await state.Update(doc=>{doc.Settings=doc.Settings with{PortalTitle="Saved portal",Revision=2};doc.Secrets["1"]=state.Protect("private-password");doc.Receipts["1:req01"]=new("1","req01","hash","1","4","rename","test","succeeded","done",DateTimeOffset.UnixEpoch);},TestContext.Current.CancellationToken);
            var disk=await File.ReadAllTextAsync(path,TestContext.Current.CancellationToken);Assert.DoesNotContain("private-password",disk);
            var reload=new NativePortalState(options);var saved=await reload.Read(TestContext.Current.CancellationToken);Assert.Equal("Saved portal",saved.Settings.PortalTitle);Assert.Equal(2,saved.Settings.Revision);Assert.Equal("succeeded",saved.Receipts["1:req01"].Status);Assert.Equal("private-password",reload.Unprotect(saved.Secrets["1"]));
            await Assert.ThrowsAsync<DemoException>(()=>reload.Update(doc=>{doc.Settings=doc.Settings with{PortalTitle="Lost update"};throw new DemoException("reject");},TestContext.Current.CancellationToken));
            Assert.Equal("Saved portal",(await reload.Read(TestContext.Current.CancellationToken)).Settings.PortalTitle);Assert.Equal(disk,await File.ReadAllTextAsync(path,TestContext.Current.CancellationToken));
        }
        finally{File.Delete(path);File.Delete(path+".pending");}
    }

    [Fact]
    public async Task SoapEscapesXmlAndUsesPerRequestBasicAuthentication()
    {
        var handler=new Handler(async request=>
        {
            Assert.Equal("Basic",request.Headers.Authorization?.Scheme);Assert.Equal(Convert.ToBase64String(Encoding.UTF8.GetBytes("SOAP:secret")),request.Headers.Authorization?.Parameter);
            var body=await request.Content!.ReadAsStringAsync();Assert.Contains("&amp;",body);Assert.Contains("&lt;",body);Assert.DoesNotContain("secret",body);
            return Reply("<result>accepted &amp; checked</result>");
        });
        Assert.Equal("accepted & checked",await new NativeSoap(new(handler)).Execute(new("http://world:7878"),"SOAP","secret","command < & >",TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task SoapFaultAndAuthenticationFailureNeverBecomeSuccess()
    {
        foreach(var code in new[]{HttpStatusCode.Unauthorized,HttpStatusCode.Forbidden})
        {
            var client=new NativeSoap(new(new Handler(_=>Task.FromResult(new HttpResponseMessage(code)))));
            Assert.Equal(503,(await Assert.ThrowsAsync<DemoException>(()=>client.Execute(new("http://world:7878"),"a","b","server info",TestContext.Current.CancellationToken))).StatusCode);
        }
        var fault=new NativeSoap(new(new Handler(_=>Task.FromResult(Reply("<SOAP-ENV:Fault><faultstring>rejected</faultstring></SOAP-ENV:Fault>",HttpStatusCode.InternalServerError)))));
        Assert.Equal(422,(await Assert.ThrowsAsync<DemoException>(()=>fault.Execute(new("http://world:7878"),"a","b","rename",TestContext.Current.CancellationToken))).StatusCode);
    }

    [Fact]
    public async Task SoapRejectsExternalEntities()
    {
        var client=new NativeSoap(new(new Handler(_=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent("<!DOCTYPE foo [<!ENTITY xxe SYSTEM 'file:///private'>]><result>&xxe;</result>")}))));
        await Assert.ThrowsAsync<XmlException>(()=>client.Execute(new("http://world:7878"),"a","b","server info",TestContext.Current.CancellationToken));
    }
    private static HttpResponseMessage Reply(string body,HttpStatusCode code=HttpStatusCode.OK)=>new(code){Content=new StringContent("<SOAP-ENV:Envelope xmlns:SOAP-ENV='http://schemas.xmlsoap.org/soap/envelope/'><SOAP-ENV:Body>"+body+"</SOAP-ENV:Body></SOAP-ENV:Envelope>")};
    private sealed class Handler(Func<HttpRequestMessage,Task<HttpResponseMessage>> send):HttpMessageHandler
    {protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)=>send(request);}
}
