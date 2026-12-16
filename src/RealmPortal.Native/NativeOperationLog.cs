using System.Globalization;
using RealmPortal.Contracts;
using RealmPortal.Native.Persistence;
namespace RealmPortal.Native;

public sealed partial class NativeBackend : IPortalOperations
{
 public async Task<OperationLogPage> GetOperationLogAsync(PortalActor actor,OperationLogQuery query,CancellationToken token=default)
 {
  actor=await GetSessionAsync(actor,token);var allowed=await AdminRealms(actor,token);var realms=allowed.Select(r=>r.Id.ToString(CultureInfo.InvariantCulture)).ToArray();var global=await GlobalAdmin(actor,token);
  OperationLogRules.Validate(query);if(query.Realm!="all"&&(query.Realm=="global"?!global:!realms.Contains(query.Realm)))throw new DemoException("Ehhez a realmhez nincs adminjog.",403);
  var scope=allowed.Where(r=>query.Realm=="all"||r.Id.ToString(CultureInfo.InvariantCulture)==query.Realm).ToArray();
  await using var connection=await Open(token);
  string[]? actors=null,actorNames=null,characters=null,owners=null;
  if(query.Actor.Trim() is {Length:>0} actorTerm)
  {
   var matches=await JournalIdentityReader.FindAccounts(connection,options.AuthDatabase,actorTerm,token);
   actors=JournalIdentityReader.Numeric(actorTerm) is {} numeric?[numeric]:matches.Keys.ToArray();actorNames=matches.Values.ToArray();

  }
  async Task<string[]> Targets(string? term,string[]? accountIds)
  {
   var keys=new List<string>();foreach(var realm in scope)
   {
    var ids=await JournalIdentityReader.FindCharacters(connection,realm.CharacterDatabase,term,accountIds,token);
    keys.AddRange(ids.Select(id=>realm.Id.ToString(CultureInfo.InvariantCulture)+":"+id));JournalIdentityReader.CheckCount(keys.Count);
   }
   return keys.ToArray();
  }
  if(query.Character.Trim() is {Length:>0} characterTerm)
  {
   if(JournalIdentityReader.Numeric(characterTerm) is {} guid)characters=scope.Select(r=>r.Id.ToString(CultureInfo.InvariantCulture)+":"+guid).ToArray();
   else characters=await Targets(characterTerm,null);
  }
  if(query.TargetAccount.Trim() is {Length:>0} ownerTerm)
  {
   var ownerIds=JournalIdentityReader.Numeric(ownerTerm) is {} id?new[]{id}:(await JournalIdentityReader.FindAccounts(connection,options.AuthDatabase,ownerTerm,token)).Keys.ToArray();
   owners=await Targets(null,ownerIds);
  }
  var selection=new OperationLogSelection(actors,actorNames,characters,owners,query.Kind=="audit"&&JournalIdentityReader.Numeric(query.Actor)is null?query.Actor.Trim().ToLowerInvariant():null);
  var page=await portalState.QueryLog(query,realms,global,token,selection);
  var targets=new Dictionary<string,JournalCharacter>();
  foreach(var realm in scope)
  {
   var ids=page.Rows.Where(r=>r.RealmId==realm.Id.ToString(CultureInfo.InvariantCulture)).Select(r=>r.CharacterId).Where(id=>id is not null&&JournalIdentityReader.Numeric(id)is not null).Select(id=>id!).Distinct().ToArray();
   foreach(var character in await JournalIdentityReader.CharacterNames(connection,realm.CharacterDatabase,ids,token))targets[realm.Id.ToString(CultureInfo.InvariantCulture)+":"+character.Id.ToString(CultureInfo.InvariantCulture)]=character;
  }
  var accountIds=page.Rows.Select(r=>r.ActorId).Where(id=>id is not null&&JournalIdentityReader.Numeric(id)is not null).Select(id=>id!).Concat(targets.Values.Where(c=>c.Account>0).Select(c=>c.Account.ToString(CultureInfo.InvariantCulture))).Distinct().ToArray();
  var names=await JournalIdentityReader.AccountNames(connection,options.AuthDatabase,accountIds,token);
  return page with{Rows=page.Rows.Select(row=>
  {
   targets.TryGetValue(row.RealmId+":"+row.CharacterId,out var target);var owner=target is {Account:>0}?target.Account.ToString(CultureInfo.InvariantCulture):null;
   return row with{Actor=row.ActorId is {} id?names.GetValueOrDefault(id,row.Actor):row.Actor,CharacterName=target?.Name is {Length:>0}?target.Name:null,TargetAccountId=owner,TargetAccountName=owner is null?null:names.GetValueOrDefault(owner)};
  }).ToArray()};
 }
}
