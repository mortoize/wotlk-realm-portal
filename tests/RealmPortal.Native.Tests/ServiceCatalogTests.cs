using System.Text.Json;
using RealmPortal.Contracts;
using Xunit;
namespace RealmPortal.Native.Tests;

public sealed class ServiceCatalogTests
{
 [Theory][InlineData("ownAccess")][InlineData("gmBypass")][InlineData("localGrant")]
 public void EffectiveRealmAccessIsOwnedAndMustBeHidden(string grant)
 {
  var flags=new Dictionary<string,object?>{{"accountId",42},{"ownAccess",false},{"gmBypass",false},{"localGrant",false},{"localDeny",false},{"pendingOperationId",null},{"moduleState","enabled"}};flags[grant]=true;
  var result=PlayerCatalogReplies.Access(JsonSerializer.SerializeToElement(new{ok=true,realmId="1",data=flags}),"1","42");Assert.True(result.Owned);
 }
 [Theory][InlineData("disabled",false,null)][InlineData("enabled",true,null)][InlineData("enabled",false,"pending-7")]
 public void DisabledDeniedOrPendingAccessCannotBePurchased(string module,bool deny,string? pending)
 {var result=PlayerCatalogReplies.Access(Access(module,deny,pending),"1","42");Assert.False(result.Owned);Assert.False(result.Available);}
 [Fact]public void AvailableAccessRequiresExactAccountRealmAndCompleteFlags()
 {
  Assert.Equal((false,true),PlayerCatalogReplies.Access(Access(),"1","42"));
  Assert.Throws<InvalidDataException>(()=>PlayerCatalogReplies.Access(Access(),"2","42"));Assert.Throws<InvalidDataException>(()=>PlayerCatalogReplies.Access(Access(),"1","43"));
  Assert.Throws<InvalidDataException>(()=>PlayerCatalogReplies.Access(JsonSerializer.SerializeToElement(new{ok=true,realmId="1",data=new{accountId=42,moduleState="enabled"}}),"1","42"));
 }
 [Fact]public void NativeStatusWithoutPendingFieldAllowsAnUnownedPurchase()
 {
  var status=JsonSerializer.SerializeToElement(new{ok=true,realmId="1",data=new{accountId="42",ownAccess=false,gmBypass=false,localGrant=false,localDeny=false,moduleState="enabled"}});
  Assert.Equal((false,true),PlayerCatalogReplies.Access(status,"1","42"));
 }
 [Fact]public void NativeReservationPageProjectsOwnJobsAndPreservesPagination()
 {
  var page=PlayerCatalogReplies.Reservations(Page([Row(20),Row(18)],true,18),"42","1",null);
  Assert.Equal("1",page.RealmId);Assert.Equal(new[]{"20","18"},page.Jobs.Select(j=>j.JobId));Assert.True(page.HasMore);Assert.Equal("18",page.NextBefore);
  var job=page.Jobs[0];Assert.Equal(5,job.ClassId);Assert.Equal(80,job.Level);Assert.Equal("pre-raid",job.Gear);Assert.Equal("discipline",job.Spec);Assert.Equal("reserved",job.Status);Assert.Equal("",job.CharacterName);Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1700000000),job.CreatedAt);
  var json=JsonSerializer.Serialize(page);Assert.DoesNotContain("account",json,StringComparison.OrdinalIgnoreCase);Assert.DoesNotContain("secret",json,StringComparison.OrdinalIgnoreCase);
 }
 [Fact]public void ReservationPageRejectsForeignAccountApplyJobDuplicatesAndInvalidCursor()
 {
  foreach(var rows in new[]{new[]{Row(20,43)},new[]{Row(20,42,"apply")},new[]{Row(20),Row(20)},new[]{Row(18),Row(20)}})Assert.Throws<InvalidDataException>(()=>PlayerCatalogReplies.Reservations(Page(rows),"42","1",null));
  Assert.Throws<InvalidDataException>(()=>PlayerCatalogReplies.Reservations(Page([Row(20)]),"42","1","20"));
  Assert.Throws<InvalidDataException>(()=>PlayerCatalogReplies.Reservations(Page([Row(20)],true,19),"42","1",null));
  Assert.Throws<InvalidDataException>(()=>PlayerCatalogReplies.Reservations(Page([],true,10),"42","1",null));
  Assert.Throws<InvalidDataException>(()=>PlayerCatalogReplies.Reservations(Page(Enumerable.Range(1,11).Select(i=>Row(100-i)).ToArray()),"42","1",null));
 }
 [Fact]public void ReservationEmptyLastPageHasNoCursorAndCursorRejectsCommandInjection()
 {
  var page=PlayerCatalogReplies.Reservations(Page([]),"42","1",null);Assert.Empty(page.Jobs);Assert.False(page.HasMore);Assert.Null(page.NextBefore);
  foreach(var value in new[]{"0","-1","20 --account OTHER","20\nserver shutdown 0","18446744073709551616"})Assert.Throws<DemoException>(()=>PlayerCatalogReplies.Cursor(value));
  Assert.Equal("20",PlayerCatalogReplies.Cursor("00020"));Assert.Null(PlayerCatalogReplies.Cursor(""));
 }
 private static JsonElement Access(string module="enabled",bool deny=false,string? pending=null)=>JsonSerializer.SerializeToElement(new{ok=true,realmId="1",data=new{accountId=42,ownAccess=false,gmBypass=false,localGrant=false,localDeny=deny,pendingOperationId=pending,moduleState=module}});
 private static object Row(int id,int account=42,string origin="reservation")=>new{jobId=id,accountId=account,origin,status="reserved",@class=5,level=80,gear="pre-raid",spec="discipline",characterName="",createdAt="2023-11-14T22:13:20Z",requestId="private-secret-request",error="private-secret-error"};
 private static JsonElement Page(object[] jobs,bool hasMore=false,int? nextBefore=null)=>JsonSerializer.SerializeToElement(new{ok=true,jobs,hasMore,nextBefore});
}
