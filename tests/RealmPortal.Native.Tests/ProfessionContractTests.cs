using System.Text.Json;
using System.Text.Json.Nodes;
using RealmPortal.Contracts;
using RealmPortal.Native.Persistence;
using RealmPortal.Native.Professions;
using Xunit;
namespace RealmPortal.Native.Tests;

public sealed class ProfessionContractTests
{
    internal static readonly string Hash=new('a',64),Revision=new('b',64);
    internal static readonly ProfessionDefinition Definition=new(202,"engineering","Engineering",true,65,6,26,["gnomish","goblin"]);
    internal static ProfessionPlan Plan(int before=375,int[]? recipes=null)=>new(1,200,42,1700000000,202,Hash,Revision,before,450,450,recipes??[1001,1002],[],[51306],[],[]);
    internal static ProfessionContext Context()=>new("9","boost",new("engineering",450,"all","gnomish"),Definition,Plan());
    internal static PortalServiceOrderRow Order()=>new(){Kind="profession",RealmId="1",CharacterId="200",ActorId="42",NativeRequestId="rp-order-one"};
    internal static JsonObject Receipt(string status="queued",bool committed=false,bool unused=false)=>new()
    {
        ["apiVersion"]=1,["moduleVersion"]="0.1.0-RC1",["ok"]=true,["jobId"]=17,["requestId"]="rp-order-one",["realmId"]=1,
        ["characterGuid"]=200,["accountId"]=42,["birth"]=1700000000,["skillId"]=202,["status"]=status,["errorCode"]="",
        ["planHash"]=Hash,["catalogRevision"]=Revision,["effectsCommitted"]=committed,["unusedProven"]=unused,
        ["learnedSpells"]=new JsonArray(),["learnedRecipes"]=new JsonArray(),["learnedAbilities"]=new JsonArray(),
        ["learnedSpecializations"]=new JsonArray(),["grantedAchievements"]=new JsonArray(),["suppressedRealmFirstAchievements"]=new JsonArray()
    };
    private static JsonElement Element(JsonObject value)=>JsonSerializer.SerializeToElement(value);
    [Theory][InlineData("trainer")][InlineData("all")]
    public void BoostCommandBindsNumericOwnerGuidProfileAndExactNativePlan(string mode)
    {
        var profile=new ProfessionOptions("engineering",450,mode,"gnomish");
        Assert.Equal("profession boost 200 --profession 202 --recipes "+mode+" --specialization gnomish --account 42 --plan-hash "+Hash+" --request-id rp-order-one --format json",
            ProfessionCommands.Submit("boost",200,42,profile,Definition,false,"rp-order-one",Hash));
        Assert.Equal("profession preview boost 200 --profession 202 --recipes "+mode+" --specialization gnomish --account 42 --format json",
            ProfessionCommands.Submit("boost",200,42,profile,Definition,true));
    }
    [Fact]public void RecipeCommandHasFixedAllModeAndPreservesSpecializationByOmission()
    {
        Assert.Equal("profession preview recipes-all 200 --profession 202 --account 42 --format json",
            ProfessionCommands.Submit("recipes-all",200,42,new("engineering"),Definition,true));
        Assert.Equal("profession status --request-id rp-order-one --format json",ProfessionCommands.Inspect("rp-order-one"));
        Assert.Equal("profession cancel --request-id rp-order-one --format json",ProfessionCommands.Inspect("rp-order-one",true));
        Assert.Throws<DemoException>(()=>ProfessionCommands.Submit("recipes-all",200,42,new("engineering",450,"trainer"),Definition,true));
    }
    [Fact]public void CommandsRejectIntermediateRanksForeignSpecializationsAndMissingPlanBinding()
    {
        Assert.Throws<DemoException>(()=>ProfessionCommands.Submit("boost",200,42,new("engineering",375),Definition,true));
        Assert.Throws<DemoException>(()=>ProfessionCommands.Submit("boost",200,42,new("engineering",450,"all","potion"),Definition,true));
        Assert.Throws<DemoException>(()=>ProfessionCommands.Submit("boost",0,42,new("engineering"),Definition,true));
        Assert.Throws<DemoException>(()=>ProfessionCommands.Submit("boost",200,0,new("engineering"),Definition,true));
        Assert.Throws<DemoException>(()=>ProfessionCommands.Submit("boost",200,42,new("engineering"),Definition,false,"request-one","bad"));
        Assert.Throws<DemoException>(()=>ProfessionCommands.Submit("rank",200,42,new("engineering"),Definition,true));
    }
    [Fact]public void ProfessionRequestIdHonorsNinetySixCharacterBoundaryAndRejectsCommandInjection()
    {
        Assert.Equal("a",ProfessionCommands.RequestId("a"));
        var maximum="rp-"+new string('x',89)+"_.:z";Assert.Equal(96,maximum.Length);Assert.Equal(maximum,ProfessionCommands.RequestId(maximum));
        foreach(var id in new[]{"",new string('x',97),"x y","x\nserver shutdown","árvíz","x--format json"})
            Assert.Throws<DemoException>(()=>ProfessionCommands.RequestId(id));
    }
    [Theory]
    [InlineData("queued",false,false,"queued",true)]
    [InlineData("applying",false,false,"applying",false)]
    [InlineData("reconciling",false,false,"reconciling",false)]
    [InlineData("completed",true,false,"completed",false)]
    [InlineData("no_changes",true,false,"no_changes",false)]
    [InlineData("cancelled",false,true,"cancelled",false)]
    [InlineData("rejected",false,true,"failed",false)]
    [InlineData("failed",false,true,"failed",false)]
    public void ReceiptStateUsesCommittedAndUnusedProofRatherThanTransportSuccess(string state,bool committed,bool unused,string expected,bool cancel)
    {
        var root=Receipt(state,committed,unused);root["ok"]=state is not ("failed" or "rejected");
        var outcome=ProfessionContract.Receipt(Element(root),Order(),Context());
        Assert.Equal(expected,outcome.Status);Assert.Equal("17",outcome.OperationId);Assert.Equal(cancel,outcome.CanCancel);
    }
    [Theory]
    [InlineData("completed",false,false)][InlineData("completed",true,true)][InlineData("no_changes",false,false)]
    [InlineData("cancelled",false,false)][InlineData("failed",false,false)][InlineData("failed",true,true)]
    [InlineData("REQUEST_NOT_FOUND",false,false)][InlineData("future",false,false)]
    public void UnprovenOrContradictoryOutcomeRetainsHold(string status,bool committed,bool unused)
    {Assert.Equal("unknown",ProfessionContract.Receipt(Element(Receipt(status,committed,unused)),Order(),Context()).Status);}
    [Theory]
    [InlineData("apiVersion",2)][InlineData("realmId",2)][InlineData("characterGuid",201)][InlineData("accountId",43)]
    [InlineData("birth",1700000001)][InlineData("skillId",171)][InlineData("jobId",0)]
    public void ReceiptRejectsWrongApiTargetIncarnationProfessionOrPreflightJob(string key,long value)
    {
        var receipt=Receipt("completed",true);receipt[key]=value;
        var outcome=ProfessionContract.Receipt(Element(receipt),Order(),Context());Assert.Equal("unknown",outcome.Status);Assert.Null(outcome.OperationId);
    }
    [Theory][InlineData("requestId")][InlineData("planHash")][InlineData("catalogRevision")]
    public void ReceiptRejectsAnotherRequestPlanOrCatalog(string key)
    {var receipt=Receipt("completed",true);receipt[key]="different";Assert.Equal("unknown",ProfessionContract.Receipt(Element(receipt),Order(),Context()).Status);}
    [Fact]public void ReceiptRequiresProofFieldsAndPreservesLargeNativeJobIdsLosslessly()
    {
        var receipt=Receipt("completed",true);receipt.Remove("effectsCommitted");Assert.Equal("unknown",ProfessionContract.Receipt(Element(receipt),Order(),Context()).Status);
        receipt=Receipt("completed",true);receipt["jobId"]=9007199254740993UL;
        Assert.Equal("9007199254740993",ProfessionContract.Receipt(Element(receipt),Order(),Context()).OperationId);
        var order=Order();order.NativeOperationId="16";Assert.Equal("unknown",ProfessionContract.Receipt(Element(Receipt()),order,Context()).Status);
    }
    [Fact]public void PreviewValidatesNativePlanAndPriceCountsOnlyPlannedRecipes()
    {
        var root=Receipt("preview");root["jobId"]=0;root["beforeSkill"]=375;root["afterSkill"]=450;root["afterMax"]=450;
        root["plannedRecipes"]=new JsonArray(1001,1002);root["plannedAbilities"]=new JsonArray(2383);root["plannedRanks"]=new JsonArray(51306);
        root["plannedSpecializations"]=new JsonArray();root["knownRecipes"]=new JsonArray(999);root["excluded"]=new JsonArray();
        var plan=ProfessionContract.Preview(Element(root),1,200,42,202,Revision);
        Assert.Equal(375,plan.BeforeSkill);Assert.Equal(new[]{1001,1002},plan.PlannedRecipes);Assert.True(plan.HasChanges);
        var prices=new Dictionary<string,string>{{"professionBase","20"},{"recipeUnit","3"}};
        Assert.Equal("26",ProfessionContract.Price("boost",plan,prices));Assert.Equal("6",ProfessionContract.Price("recipes-all",plan,prices));
        root["accountId"]=43;Assert.Throws<InvalidDataException>(()=>ProfessionContract.Preview(Element(root),1,200,42,202,Revision));
        var empty=plan with{BeforeSkill=450,PlannedRecipes=[],PlannedAbilities=[],PlannedRanks=[]};
        Assert.False(empty.HasChanges);Assert.Equal("0",ProfessionContract.Price("boost",empty,prices));
    }
    [Fact]public void NativeCatalogPolicyIsOptInAndPublicProjectionContainsNoOperationalIdentifiers()
    {
        var root=new JsonObject
        {
            ["apiVersion"]=1,["moduleVersion"]="0.1.0-RC1",["ok"]=true,["realmId"]=1,["enabled"]=true,["databaseReady"]=true,
            ["catalogReady"]=true,["catalogRevision"]=Revision,["execution"]="next_human_login",["targetSkill"]=450,["botsSupported"]=false,
            ["professions"]=new JsonArray(new JsonObject{["key"]="engineering",["skillId"]=202,["primary"]=true,["minimumLevel"]=65,
                ["trainerEntries"]=6,["allEntries"]=26,["specializations"]=new JsonArray("gnomish","goblin")})
        };
        var native=ProfessionContract.Catalog(Element(root),1);Assert.True(native.Ready);
        var settings=new AdminSettings([],new(),new(),[],false,"server-day","0",48,"dalaran","");
        Assert.False(native.Public("1",settings).Ready);
        var visible=native.Public("1",settings with{Professions=new(Configured:true)});Assert.True(visible.Ready);Assert.Equal("Engineering",Assert.Single(visible.Professions).Name);
        var json=JsonSerializer.Serialize(visible);Assert.DoesNotContain("ModuleVersion",json);Assert.DoesNotContain("CatalogRevision",json);Assert.DoesNotContain("Principal",json);
        root["apiVersion"]=2;Assert.Throws<InvalidDataException>(()=>ProfessionContract.Catalog(Element(root),1));
    }
    [Fact]public void NativeProfessionAliasesAndPolicyNeverInventRankOrDiscoveryFlags()
    {
        Assert.Equal("blacksmithing",ProfessionPolicyRules.Canonical("blacksmith"));Assert.Equal("first-aid",ProfessionPolicyRules.Canonical("firstaid"));
        ProfessionPolicyRules.Validate(new(true,["blacksmithing"],["trainer"],"trainer"));
        Assert.Throws<DemoException>(()=>ProfessionPolicyRules.Validate(new(true,["blacksmith"],["all"])));
        Assert.Throws<DemoException>(()=>ProfessionPolicyRules.Validate(new(true,null,["discovery"])));
        Assert.Throws<DemoException>(()=>ProfessionPolicyRules.Validate(new(true,null,["trainer"],"all")));
    }
}
