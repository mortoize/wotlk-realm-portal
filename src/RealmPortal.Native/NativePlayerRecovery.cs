using RealmPortal.Contracts;
namespace RealmPortal.Native;

public sealed partial class NativeBackend
{
 private async Task<CommandResult> PlayerUnstuck(PortalActor actor,CommandRequest request,CancellationToken token)
 {
  NativeAdminCommands.RequestKey(request.RequestId);
  var realm=options.Realms.FirstOrDefault(r=>r.Id.ToString()==request.RealmId&&r.Enabled)??throw new DemoException("A realm nem elérhető.",404);
  if(!uint.TryParse(request.CharacterId,out var guid)||guid==0)throw new DemoException("Válassz pontos karaktert.");
  var gate=characterLocks.GetOrAdd(request.RealmId+":"+request.CharacterId,_=>new(1,1));await gate.WaitAsync(token);
  try{
   var doc=await portalState.Read(token);var key=actor.AccountId+":"+request.RequestId;var hash=NativeRequestFingerprint.Hash(request);
   if(doc.Receipts.TryGetValue(key,out var prior)){if(prior.ActorId!=actor.AccountId||prior.Hash!=hash)throw new DemoException("Eltérő ismételt kérés.",409);return new(prior.Message,await GetSnapshotAsync(actor,token));}
   var character=(await Characters(realm," AND c.guid=@guid AND c.account=@owner","c.guid",1,p=>{p.AddWithValue("@guid",guid);p.AddWithValue("@owner",actor.AccountId);},token)).FirstOrDefault()?.Private??throw new DemoException("A karakter nem található.",404);
   if(playerServices is not null&&await playerServices.ActiveCharacterAsync(request.RealmId!,character.Id,token))throw new DemoException("A karakterhez folyamatban lévő szolgáltatásrendelés tartozik.",409);
   if(character.IsBot)throw new DemoException("Ez a művelet játékoskarakterhez használható.",403);
   CharacterActionRules.Validate("unstuck",character);
   if(request.ExpectedRevision!=character.Revision)throw new DemoException("A célkarakter állapota megváltozott. Ellenőrizd újra.",409);
   var now=time.GetUtcNow();var minutes=(doc.Settings.Policies??new()).UnstuckCooldownMinutes;
   if(doc.Receipts.Values.Any(r=>r.Action=="PlayerUnstuck"&&r.ActorId==actor.AccountId&&r.RealmId==request.RealmId&&r.CharacterId==character.Id&&(r.Status=="unknown"||r.Status=="accepted"&&r.At.AddMinutes(minutes)>now)))throw new DemoException("Az Unstuck még nem használható újra. Frissítsd a karakter állapotát.",409);
   var receipt=new NativeReceipt(actor.AccountId,request.RequestId,hash,request.RealmId!,character.Id,"PlayerUnstuck","Játékos Unstuck","unknown","Az Unstuck eredménye ellenőrzést igényel.",now);
   await portalState.Update(d=>{if(d.Receipts.ContainsKey(key))throw new DemoException("A kérés már folyamatban van.",409);d.Receipts[key]=receipt;},token);
   var moved=false;
   try{
    await Soap(realm,NativeAdminCommands.Action("unstuck",character.Name,capital:character.Homebind is null?Capital(character.Capital):null),token);moved=true;
    if(character.IsDead&&!character.ResurrectionPending)await Soap(realm,NativeAdminCommands.Action("revive",character.Name),token);
    receipt=receipt with{Status="accepted",Message=character.IsDead?"A karakter visszakerült a célhelyre. A feltámasztás a következő belépéskor teljesül.":"A karakter visszakerült a célhelyre."};
   }catch(DemoException e)when(e.StatusCode<500){receipt=receipt with{Status=moved?"partial":"failed",Message=moved?"A teleportálás sikerült, a feltámasztást ellenőrizni kell.":e.Message};}
   catch(Exception e)when(e is HttpRequestException or TaskCanceledException or DemoException){ }
   await portalState.Update(d=>{d.Receipts[key]=receipt;d.Audit.Add(new(receipt.RealmId,new(actor.Name,"PlayerUnstuck",receipt.Reason,receipt.Message,time.GetUtcNow())));},CancellationToken.None);
   return new(receipt.Message,await GetSnapshotAsync(actor,token));
  }finally{gate.Release();}
 }
}
