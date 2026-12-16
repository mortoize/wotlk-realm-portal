using System.Globalization;
using System.Text.Json;
using RealmPortal.Contracts;
namespace RealmPortal.Native;

public sealed partial class NativeBackend:IPortalPlayerServices
{
 private async Task<(PortalActor Actor,NativeRealm Realm,AdminSettings Settings)> ServiceScope(PortalActor actor,string realm,CancellationToken token)
 {
  actor=await GetSessionAsync(actor,token);var settings=(await portalState.ReadConfiguration(token)).Settings;
  var target=Realm(realm);
  if(target is null||!target.Enabled||settings.Realms.FirstOrDefault(r=>r.Id==realm)?.Enabled!=true)throw new DemoException("A realm nem elérhető.",404);
  return(actor,target,settings);
 }
 public async Task<PlayerServiceCatalog> GetPlayerServicesAsync(PortalActor actor,string realm,CancellationToken token=default)
 {
  var scope=await ServiceScope(actor,realm,token);var result=new List<PlayerServiceInfo>();
  foreach(var service in PlayerCatalog(scope.Settings))
  {
   if(service.Kind is not ("dm" or "pb")||!service.Available){result.Add(service);continue;}
   try
   {
    using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(TimeSpan.FromSeconds(5));
    using var json=FastForwardReply(await Soap(scope.Realm,(service.Kind=="dm"?"dm":"playerbots")+" access status "+WotlkCredentials.AccountName(scope.Actor.Name)+" --format json",timeout.Token));
    var status=PlayerCatalogReplies.Access(json.RootElement,realm,scope.Actor.AccountId);
    if(!status.Owned)result.Add(service with{Available=status.Available,Reason=status.Available?"":"A hozzáférés adminellenőrzést igényel."});
   }
   catch(Exception e)when(e is HttpRequestException or InvalidDataException or JsonException or DemoException or OperationCanceledException or KeyNotFoundException or InvalidOperationException)
   {token.ThrowIfCancellationRequested();result.Add(service with{Available=false,Reason="A hozzáférés állapota most nem ellenőrizhető. Próbáld újra."});}
  }
  var professions=await PublicProfessionCatalog(scope.Realm,scope.Settings,token);
  for(var i=0;i<result.Count;i++)if(result[i].Kind is "profession" or "recipes"&&!professions.Ready)result[i]=result[i] with{Available=false,Reason=professions.Reason};
  for(var i=0;i<result.Count;i++)if(result[i].Kind=="recipes"&&!professions.RecipeModes.Contains("all"))result[i]=result[i] with{Available=false,Reason="A teljes recipe csomag jelenleg nem rendelhető."};
  return new(realm,result.ToArray(),professions);
 }
 public async Task<FastForwardReservationPage> GetFastForwardReservationsAsync(PortalActor actor,string realm,string? before=null,CancellationToken token=default)
 {
  var scope=await ServiceScope(actor,realm,token);
  var cursor=PlayerCatalogReplies.Cursor(before);
  using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(TimeSpan.FromSeconds(6));
  using var json=FastForwardReply(await Soap(scope.Realm,"ff list --account "+WotlkCredentials.AccountName(scope.Actor.Name)+" --kind reservation --state all --limit 10 --format json"+(cursor is null?"":" --before "+cursor),timeout.Token));
  return PlayerCatalogReplies.Reservations(json.RootElement,scope.Actor.AccountId,realm,cursor);
 }
}

public static class PlayerCatalogReplies
{
 public static string? Cursor(string? value)
 {
  if(string.IsNullOrEmpty(value))return null;
  if(!uint.TryParse(value,NumberStyles.None,CultureInfo.InvariantCulture,out var id)||id==0)throw new DemoException("Érvénytelen lapozási azonosító.");
  return id.ToString(CultureInfo.InvariantCulture);
 }
 public static (bool Owned,bool Available) Access(JsonElement root,string realm,string account)
 {
  if(!Yes(root,"ok")||!root.TryGetProperty("data",out var data)||data.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Invalid access reply.");
  if(Text(root,"realmId")!=realm||Text(data,"accountId")!=account)throw new InvalidDataException("Access scope mismatch.");
  foreach(var key in new[]{"ownAccess","gmBypass","localGrant","localDeny"})if(!data.TryGetProperty(key,out var flag)||flag.ValueKind is not (JsonValueKind.True or JsonValueKind.False))throw new InvalidDataException("Incomplete access reply.");
  var owned=Yes(data,"ownAccess")||Yes(data,"gmBypass")||Yes(data,"localGrant");
  return(owned,Text(data,"moduleState")=="enabled"&&!Yes(data,"localDeny")&&Text(data,"pendingOperationId").Length==0);
 }
 public static FastForwardReservationPage Reservations(JsonElement root,string account,string realm,string? before)
 {
  if(!Yes(root,"ok"))throw new InvalidDataException("Invalid reservation reply.");
  var jobs=root.GetProperty("jobs");if(jobs.ValueKind!=JsonValueKind.Array||jobs.GetArrayLength()>10)throw new InvalidDataException("Invalid reservation page.");
  var rows=new List<FastForwardReservation>();ulong previous=before is null?ulong.MaxValue:ulong.Parse(before,CultureInfo.InvariantCulture);
  foreach(var row in jobs.EnumerateArray())
  {
   if(Text(row,"accountId")!=account||Text(row,"origin")!="reservation"||!ulong.TryParse(Text(row,"jobId"),out var id)||id==0||id>=previous)throw new InvalidDataException("Reservation scope/order mismatch.");
   previous=id;var classId=row.GetProperty("class").GetInt32();var level=row.GetProperty("level").GetInt32();
   if(classId is <1 or >11||classId==10||level is not (60 or 70 or 80))throw new InvalidDataException("Invalid reservation profile.");
   var date=row.GetProperty("createdAt");DateTimeOffset? created=null;
   if(date.ValueKind!=JsonValueKind.Null)
   {
    if(date.ValueKind!=JsonValueKind.String||!DateTimeOffset.TryParseExact(date.GetString(),"yyyy-MM-dd'T'HH:mm:ss'Z'",CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out var stamp))throw new InvalidDataException("Invalid native UTC timestamp.");
    created=stamp;
   }
   rows.Add(new(id.ToString(CultureInfo.InvariantCulture),Text(row,"status"),classId,level,Text(row,"gear"),Text(row,"spec"),Text(row,"characterName"),created));
  }
  var more=Yes(root,"hasMore");var next=more?Cursor(Text(root,"nextBefore")):null;
  if(more&&(rows.Count==0||next!=rows[^1].JobId))throw new InvalidDataException("Invalid reservation cursor.");
  return new(realm,rows.ToArray(),more,next);
 }
 private static string Text(JsonElement json,string key)=>json.TryGetProperty(key,out var value)&&value.ValueKind!=JsonValueKind.Null?value.ToString():"";
 private static bool Yes(JsonElement json,string key)=>json.TryGetProperty(key,out var value)&&value.ValueKind==JsonValueKind.True;
}
