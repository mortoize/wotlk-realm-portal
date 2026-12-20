using System.Text.Json;
using RealmPortal.Native.Trade;
using Xunit;

namespace RealmPortal.Native.Tests;

public sealed class NativeTradeProtocolTests
{
    private static readonly NativeTradeScope Scope=new("1","wotlk","monster","storage-one","PORTALSOAP");
    private static string Response(string status,string effect,bool durable=true,string? action="commit",string storage="storage-one",bool receipt=true)=>JsonSerializer.Serialize(new{api=1,schema=1,realm="1",auth_domain="wotlk",environment="monster",storage_id=storage,request_id="request-one",operation_id="operation-one",action,status,effect,durable,error=status=="unknown"?"NOT_FOUND":"",receipt=receipt?new{kind="character",escrow_id="reserve-one",escrow_revision="2",character_guid="237",birth="1797681600",target_account="154",manifest_revision="native-manifest"}:null,escrow=new{kind="character",state="committed",revision="2",manifest_revision="native-manifest"}});
    [Fact]public void ActualApi1UsesPhysicalScopeBirthAndEscrowRevisionWithoutInventedFormatOption()
    {
        Assert.Equal("portaltrade reserve --realm 1 --auth-domain wotlk --environment monster --storage-id storage-one --request-id request-one --kind character --source-account 153 --source-character 237 --source-birth 1797681600 --revision preview-one",NativeTradeProtocol.Reserve(Scope,"request-one","character","153","237","1797681600","preview-one"));
        Assert.Equal("portaltrade commit --realm 1 --auth-domain wotlk --environment monster --storage-id storage-one --request-id request-one --escrow-id reserve-one --revision 2 --receiver-account 154",NativeTradeProtocol.Commit(Scope,"request-one","reserve-one","2","character","154"));
        Assert.Contains("--receiver-character 238 --receiver-birth 1797681601",NativeTradeProtocol.Commit(Scope,"request-one","reserve-one","2","gold","154","238","1797681601"));
        Assert.EndsWith("--target-request-id request-one",NativeTradeProtocol.Cancel(Scope,"cancel-one","request-one"));
        Assert.DoesNotContain("--storage-id",NativeTradeProtocol.Capabilities(Scope with{StorageId=""}));
    }
    [Theory][InlineData("01")][InlineData("-1")][InlineData("0")][InlineData("4294967296")][InlineData("1 --kind gold")]
    public void NumericIdentifiersAreBoundedCanonicalDecimalStrings(string value)=>Assert.Throws<InvalidDataException>(()=>NativeTradeProtocol.Reserve(Scope,"request-one","character",value,"237","1797681600","preview-one"));
    [Theory][InlineData("x y")][InlineData("x\n--kind gold")][InlineData("x\"y")][InlineData("x;y")]
    public void NativeOptionsRejectCommandInjectionAndUnrelatedFields(string value)
    {Assert.Throws<InvalidDataException>(()=>NativeTradeProtocol.Reserve(Scope,"request-one","character","153","237","1797681600",value));Assert.Throws<InvalidDataException>(()=>NativeTradeProtocol.Commit(Scope,"request-one","reserve-one","2","character","154","238","1797681600"));}
    [Theory][InlineData("accepted","unknown",false)][InlineData("waiting","none",true)][InlineData("finalizing","committed",true)][InlineData("unknown","unknown",false)]
    public void PendingFinalizingAndNotFoundAreNeitherCompletionNorNoEffectProof(string status,string effect,bool durable)
    {var reply=NativeTradeProtocol.ReadOperation(Response(status,effect,durable),Scope,"request-one","commit");Assert.False(reply.Completed);Assert.False(reply.DefinitiveNoEffect);}
    [Fact]public void OnlyDurableTerminalEffectsCompleteAndWrongScopeRequestOrActionAreRejected()
    {
        Assert.True(NativeTradeProtocol.ReadOperation(Response("completed","committed"),Scope,"request-one","commit").Completed);
        Assert.False(NativeTradeProtocol.ReadOperation(Response("completed","reserved"),Scope,"request-one","commit").Completed);
        Assert.False(NativeTradeProtocol.ReadOperation(Response("completed","committed",receipt:false),Scope,"request-one","commit").Completed);
        Assert.True(NativeTradeProtocol.ReadOperation(Response("rejected","none"),Scope,"request-one","commit").DefinitiveNoEffect);
        Assert.Throws<InvalidDataException>(()=>NativeTradeProtocol.ReadOperation(Response("completed","committed",storage:"other-storage"),Scope,"request-one","commit"));
        Assert.Throws<InvalidDataException>(()=>NativeTradeProtocol.ReadOperation(Response("completed","committed"),Scope,"other-request","commit"));
        Assert.Throws<InvalidDataException>(()=>NativeTradeProtocol.ReadOperation(Response("completed","committed",action:"return"),Scope,"request-one","commit"));
    }
}
