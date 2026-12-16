using System.Text.Json;
using System.Text.Json.Nodes;
using RealmPortal.Contracts;
using Xunit;
namespace RealmPortal.Native.Tests;

public sealed class FastForwardCompatibilityTests
{
    public static IEnumerable<object[]> Profiles()
    {
        var specs=new(string Class,string Label,string Spec,string Role)[]
        {
            ("warrior","Arms","arms","dd"),("warrior","Fury","fury","dd"),("warrior","Protection","protection","tank"),
            ("paladin","Holy","holy","heal"),("paladin","Protection","protection","tank"),("paladin","Retribution","retribution","dd"),
            ("hunter","Beast Mastery","beast-mastery","dd"),("hunter","Marksmanship","marksmanship","dd"),("hunter","Survival","survival","dd"),
            ("rogue","Assassination","assassination","dd"),("rogue","Combat","combat","dd"),("rogue","Subtlety","subtlety","dd"),
            ("priest","Discipline","discipline","heal"),("priest","Holy","holy","heal"),("priest","Shadow","shadow","dd"),
            ("death-knight","Blood tank","blood","tank"),("death-knight","Frost","frost","dd"),("death-knight","Unholy","unholy","dd"),
            ("shaman","Elemental","elemental","dd"),("shaman","Enhancement","enhancement","dd"),("shaman","Restoration","restoration","heal"),
            ("mage","Arcane","arcane","dd"),("mage","Fire","fire","dd"),("mage","Frost","frost","dd"),
            ("warlock","Affliction","affliction","dd"),("warlock","Demonology","demonology","dd"),("warlock","Destruction","destruction","dd"),
            ("druid","Balance","balance","dd"),("druid","Feral Cat","cat","dd"),("druid","Feral Bear","bear","tank"),("druid","Restoration","restoration","heal")
        };
        foreach(var spec in specs)foreach(var level in new[]{60,70,80})foreach(var gear in new[]{"normal","heroic","pre-raid"})
        {
            if(level==60&&gear=="heroic")continue;
            yield return [spec.Class,spec.Label,spec.Spec,spec.Role,level,gear];
        }
    }
    [Theory][MemberData(nameof(Profiles))]
    public void EveryNativeProfileUsesExactRaidRoleSpecAndReservationClass(string classKey,string label,string spec,string role,int level,string gear)
    {
        var suffix=" --level "+level+" --gear "+gear+" --role "+role+" --spec "+spec;
        if(gear=="pre-raid")suffix+=" --raid "+(level==60?"molten-core":level==70?"karazhan":"icc");
        Assert.Equal("ff preview Testchar"+suffix+" --format json",NativeAdminCommands.FastForward("Testchar",new("apply",classKey,level,gear,label),true,"request-one"));
        Assert.Equal("ff apply Testchar"+suffix+" --request-id request-one --format json",NativeAdminCommands.FastForward("Testchar",new("apply",classKey,level,gear,label),false,"request-one"));
        Assert.Equal("ff reserve ALICE --class "+classKey+suffix+" --request-id request-one --format json",NativeAdminCommands.FastForward("ALICE",new("prepare",classKey,level,gear,label),false,"request-one"));
    }
    [Fact]public void NativeSelectorsDisambiguateJobIdsFromNumericLegacyRequestIds()
    {
        Assert.Equal("--job-id 42",NativeAdminCommands.FastForwardReference("00042",true));
        Assert.Equal("--request-id 42",NativeAdminCommands.FastForwardReference("42"));
        Assert.Equal("--request-id rp-order-one",NativeAdminCommands.FastForwardReference("rp-order-one"));
        foreach(var value in new[]{"0","4294967296","42 --account OTHER"})Assert.Throws<DemoException>(()=>NativeAdminCommands.FastForwardReference(value,true));
        foreach(var value in new[]{"",new string('x',65),"x\nserver shutdown"})Assert.Throws<DemoException>(()=>NativeAdminCommands.FastForwardReference(value));
    }
    [Fact]public void NewRequestIdUsesNativeSixtyFourCharacterLimitAndCannotBePurelyNumeric()
    {
        var maximum=new string('x',64);Assert.Equal(maximum,NativeAdminCommands.FastForwardRequestKey(maximum));
        foreach(var value in new[]{new string('x',65),"12345","a.b","a:b","x\nkick"})Assert.Throws<DemoException>(()=>NativeAdminCommands.FastForwardRequestKey(value));
    }
    [Theory][InlineData("failed",false)][InlineData("failed",true)][InlineData("expired",false)]
    public void FailedAndLegacyExpiredNativeJobsNeverAutomaticallyReleaseTheHold(string status,bool canCancel)
    {
        var root=Reply(status);root["canCancel"]=canCancel;
        var outcome=PlayerServiceReplies.FastForward(JsonSerializer.SerializeToElement(root),ProfessionContractTests.Order(),Quote(),"99");
        Assert.Equal("needs_attention",outcome.Status);Assert.Equal(canCancel,outcome.CanCancel);
    }
    [Fact]public void CancellationNeedsAnUnusedNativeReceiptAndRelocationRemainsConsumedAndNonCancelable()
    {
        var root=Reply("cancelled");root["used"]=true;
        Assert.Equal("unknown",PlayerServiceReplies.FastForward(JsonSerializer.SerializeToElement(root),ProfessionContractTests.Order(),Quote(),"99").Status);
        root["used"]=false;Assert.Equal("cancelled",PlayerServiceReplies.FastForward(JsonSerializer.SerializeToElement(root),ProfessionContractTests.Order(),Quote(),"99").Status);
        root=Reply("relocating");root["used"]=true;root["canCancel"]=false;
        var outcome=PlayerServiceReplies.FastForward(JsonSerializer.SerializeToElement(root),ProfessionContractTests.Order(),Quote(),"99");
        Assert.Equal("relocating",outcome.Status);Assert.False(outcome.CanCancel);
    }
    [Fact]public void NativeReservationTimestampsAcceptIsoUtcAndUnknownHistoryWithoutInventingDates()
    {
        JsonElement Page(JsonNode? stamp)=>JsonSerializer.SerializeToElement(new JsonObject{["ok"]=true,["hasMore"]=false,["nextBefore"]=null,
            ["jobs"]=new JsonArray(new JsonObject{["jobId"]=2,["accountId"]=42,["origin"]="reservation",["class"]=5,["level"]=80,
            ["gear"]="pre-raid",["spec"]="priest.discipline",["status"]="reserved",["characterName"]="",["createdAt"]=stamp})});
        var known=PlayerCatalogReplies.Reservations(Page(JsonValue.Create("2026-12-16T08:00:00Z")),"42","1",null);
        Assert.Equal(new DateTimeOffset(2026,12,16,8,0,0,TimeSpan.Zero),Assert.Single(known.Jobs).CreatedAt);
        Assert.Null(Assert.Single(PlayerCatalogReplies.Reservations(Page(null),"42","1",null).Jobs).CreatedAt);
        Assert.Throws<InvalidDataException>(()=>PlayerCatalogReplies.Reservations(Page(JsonValue.Create(1700000000)),"42","1",null));
        Assert.Throws<InvalidDataException>(()=>PlayerCatalogReplies.Reservations(Page(JsonValue.Create("16/12/2026")),"42","1",null));
    }
    private static JsonObject Reply(string status)=>new(){["requestId"]="rp-order-one",["accountId"]=42,["jobId"]=17,["status"]=status,
        ["level"]=80,["gear"]="normal",["characterGuid"]=200,["planHash"]="99",["canCancel"]=false,["used"]=false};
    private static QuoteInfo Quote()=>new("q","ff","FastForward","1","200","Testchar",1,"7",default,[],new("ff","1","200",FastForward:new("apply","priest",80,"normal","Discipline")));
}
