using RealmPortal.Native.Store;
using Xunit;
namespace RealmPortal.Native.Tests;
public sealed class StoreDeliveryTests
{
 private static StoreMailProof Exact=>new(123,42,42,"Store order","Frozen body",0,0,0,61,456,789,1);
 [Fact]public void ExactPersistedGmParcelProvesDelivery()=>Assert.Equal("123",StoreDelivery.Confirm([Exact],42,"Store order","Frozen body",789));
 [Fact]public void MissingClaimedOrDuplicateMailRemainsUncertain()
 {
  Assert.Null(StoreDelivery.Confirm([],42,"Store order","Frozen body",789));
  Assert.Null(StoreDelivery.Confirm([Exact with{ItemGuid=null,ItemId=null,Count=null}],42,"Store order","Frozen body",789));
  Assert.Null(StoreDelivery.Confirm([Exact,Exact with{MailId=124}],42,"Store order","Frozen body",789));
 }
 [Theory][InlineData("receiver")][InlineData("sender")][InlineData("subject")][InlineData("body")][InlineData("money")][InlineData("cod")][InlineData("type")][InlineData("stationery")][InlineData("item")][InlineData("count")][InlineData("guid")]
 public void AParcelMismatchNeverCreditsTheOrder(string field)
 {
  var proof=field switch{"receiver"=>Exact with{Receiver=43},"sender"=>Exact with{Sender=43},"subject"=>Exact with{Subject="Other order"},"body"=>Exact with{Body="Other payload"},"money"=>Exact with{Money=1},"cod"=>Exact with{Cod=1},"type"=>Exact with{MessageType=1},"stationery"=>Exact with{Stationery=41},"item"=>Exact with{ItemId=790},"count"=>Exact with{Count=2},_=>Exact with{ItemGuid=0}};
  Assert.Null(StoreDelivery.Confirm([proof],42,"Store order","Frozen body",789));
 }
}
