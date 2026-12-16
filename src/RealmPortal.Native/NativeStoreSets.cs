using System.Globalization;
using System.Text.Json;
using MySqlConnector;
using RealmPortal.Contracts;
using RealmPortal.Native.Persistence;
using RealmPortal.Native.Store;
namespace RealmPortal.Native;
public sealed partial class NativeBackend:IPortalStoreEditor
{
 private sealed record StoreSetContext(string Catalog,int PolicyRevision,StoreSetDefinition Set,string[] Hashes,StoreStack[] Stacks);
 public async Task<StorePolicyPreview> PreviewStorePolicyAsync(PortalActor actor,string realm,StorePolicy policy,CancellationToken token=default)
 {actor=await GetSessionAsync(actor,token);await AdminRealm(actor,realm,token);var settings=(await portalState.ReadConfiguration(token)).Settings;return await StoreCatalog.PreviewAsync(realm,policy,token,StoreTaxonomy.Categories.Where(x=>StoreCategory(settings,x)).ToArray());}
 public async Task<StoreSetProduct> PreviewStoreSetAsync(PortalActor actor,string realm,StoreSetDefinition input,CancellationToken token=default)
 {
  actor=await GetSessionAsync(actor,token);await AdminRealm(actor,realm,token);StoreSetRules.Validate(input);var(_,settings)=await StoreRealm(realm,token);var data=await StoreCatalog.ItemsAsync(realm,input.Lines!.Select(x=>x.ItemId).Distinct().ToArray(),token);return SetProduct(input,data.Items,data.Policy,data.Version,settings,null,true);
 }
 public async Task<StoreSetDefinition> SaveStoreSetAsync(PortalActor actor,string realm,StoreSetDefinition input,CancellationToken token=default)
 {actor=await GetSessionAsync(actor,token);await AdminRealm(actor,realm,token);return await StoreCatalog.SaveSetAsync(realm,input,actor.Name,time.GetUtcNow().UtcTicks,token);}
 public async Task DeleteStoreSetAsync(PortalActor actor,string realm,StoreSetDelete input,CancellationToken token=default)
 {actor=await GetSessionAsync(actor,token);await AdminRealm(actor,realm,token);await StoreCatalog.DeleteSetAsync(realm,input,actor.Name,time.GetUtcNow().UtcTicks,token);}
 public async Task<StoreSetDefinition> ImportStoreFfAsync(PortalActor actor,string realm,StoreFfImport input,CancellationToken token=default)
 {
  actor=await GetSessionAsync(actor,token);var native=await AdminRealm(actor,realm,token);string command;CharacterInfo? character=null;
  if(input.JobId is {} job)
  {if(input.Profile is not null||input.CharacterId is not null)throw new DemoException("Érvénytelen FastForward jobazonosító.");command="ff status "+NativeAdminCommands.FastForwardReference(job,true)+" --format json";}
  else
  {
   character=await AdminCharacter(actor,realm,input.CharacterId,token);var profile=input.Profile??throw new DemoException("FastForward-profil szükséges.");
   if(profile.Mode!="apply"||profile.ClassKey!=character.ClassKey||profile.Level<character.Level||character.IsBot)throw new DemoException("Válassz a FF-profilhoz megfelelő emberi mintakaraktert.");
   command=NativeAdminCommands.FastForward(character.Name,profile,true,"store-set-preview");
  }
  using var reply=FastForwardReply(await Soap(native,command,token));return StoreFfPlans.Parse(reply.RootElement,character?.Id,input.Profile);
 }
 public async Task<StoreSetPage> GetStoreSetsAsync(PortalActor actor,StoreQuery query,bool admin=false,CancellationToken token=default)
 {
  actor=await GetSessionAsync(actor,token);var(native,settings)=await StoreRealm(query.RealmId,token);if(admin)await AdminRealm(actor,query.RealmId,token);
  var sets=await StoreCatalog.SetsAsync(query,admin,token);var data=await StoreCatalog.ItemsAsync(query.RealmId,sets.Rows.SelectMany(x=>x.Lines??[]).Select(x=>x.ItemId).Distinct().ToArray(),token);
  var owner=admin||query.CharacterId is null?null:await StoreCharacter(actor,native,query.CharacterId,token);
  if(!admin&&(!data.Policy.Enabled||!options.EnableAdminActions))return new([],0,1,1,false);
  var fresh=admin||await StoreSourceReady(native,token);
  return new(sets.Rows.Select(set=>{var p=SetProduct(set,data.Items,data.Policy,data.Version,settings,owner,admin);return fresh?p:p with{CanBuy=false,Reason="A Store kínálata frissül. Próbáld újra."};}).ToArray(),sets.Total,sets.Page,sets.Pages,Refreshing:!fresh);
 }
 private StoreSetProduct SetProduct(StoreSetDefinition set,IReadOnlyDictionary<int,PortalStoreItemRow> rows,StorePolicy policy,string version,AdminSettings settings,StoreOwner? owner,bool admin)
 {
  var members=new List<StoreSetMember>();string reason="";
  foreach(var line in set.Lines??[])
  {
   StoreProduct? product=null;string issue="";
   if(!rows.TryGetValue(line.ItemId,out var row))issue="A szett egyik itemje nincs a katalógusban.";
   else
   {
    product=MySqlStore.Product(row);if(!MySqlStore.Eligible(row)||row.Disabled||!row.Included||MySqlStore.State(row)!="approved")issue=product.Reason.Length>0?product.Reason:"A szett egyik itemje nem engedélyezett.";
    else if(!StoreCategory(settings,row.Category))issue="Ez a kategória jelenleg szünetel.";
    else if(!admin&&owner is not null)issue=StoreEligibility(MySqlStore.Template(row),owner);
   }
   if(issue.Length>0&&reason.Length==0)reason=issue;members.Add(new(line,product,issue));
  }
  if(members.Count==0)reason="A szett üres.";
  var price=StoreSetRules.Price(set,rows.ToDictionary(x=>x.Key,x=>x.Value.Price));
  if(reason.Length==0)
  {
   if(!policy.Enabled||!options.EnableAdminActions)reason="A Store jelenleg szünetel.";
   else if(!set.Enabled)reason="A szett jelenleg nem aktív.";
   else if(!admin&&owner is null)reason="Válassz saját célkaraktert.";
   else if(!admin&&set.ClassKey!="all"&&set.ClassKey!=owner!.Character.ClassKey)reason="A szett másik class számára készült.";
   else if(price is null)reason="A szett árazásra vár.";
  }
  if(reason.Length==0&&!admin&&owner is not null)
   foreach(var group in (set.Lines??[]).GroupBy(x=>x.ItemId)){var t=MySqlStore.Template(rows[group.Key]);if(t.MaxCount>0&&owner.Items.GetValueOrDefault(group.Key)+group.Sum(x=>x.Quantity)>t.MaxCount){reason="A szett túllépi egy Unique item korlátját.";break;}}
  return new(set,price,reason.Length==0,reason,members.ToArray(),version,policy.Revision);
 }
 private async Task<ServicePreview> PreviewStoreSet(PortalActor actor,QuoteRequest request,CancellationToken token)
 {
  if(request.FastForward is not null||request.Profession is not null||request.AdminAction is not null||!Guid.TryParseExact(request.ProductId,"N",out _))throw new DemoException("Válassz pontos itemszettet.");
  var(native,settings)=await StoreRealm(request.RealmId,token);var set=await StoreCatalog.SetAsync(request.RealmId,request.ProductId!,token);
  await RequireStoreSource(native,token);
  var data=await StoreCatalog.ItemsAsync(request.RealmId,(set.Lines??[]).Select(x=>x.ItemId).Distinct().ToArray(),token);var owner=await StoreCharacter(actor,native,request.CharacterId,token);
  var product=SetProduct(set,data.Items,data.Policy,data.Version,settings,owner,false);if(!product.CanBuy)throw new DemoException(product.Reason,409);
  var templates=data.Items.ToDictionary(x=>x.Key,x=>MySqlStore.Template(x.Value));var stacks=StoreSetRules.Stacks(set.Lines!,templates);
  await Soap(native,"server info",token);foreach(var t in templates.Values)await ValidateStoreLiveTemplate(native,t,token);
  var context=new StoreSetContext(data.Version,data.Policy.Revision,set,templates.OrderBy(x=>x.Key).Select(x=>x.Value.Fingerprint).ToArray(),stacks);
  var details=product.Members.Select(x=>x.Product!.Name+" × "+x.Line.Quantity).Append("Kézbesítés a kiválasztott karakter játékbeli postaládájába.").Append("A SHARD csak a teljes szett igazolt kézbesítése után kerül levonásra.").ToArray();
  return new(new("","store-set",set.Name,request.RealmId,owner.Character.Id,owner.Character.Name,owner.Character.Revision,product.Price!,DateTimeOffset.MinValue,details,request),JsonSerializer.Serialize(context),settings.Revision,"character:"+request.RealmId+":"+owner.Character.Id);
 }
 private static string SetSubject(PortalServiceOrderRow order,int part,int count)=>"RealmPortal Set "+NativeAdminCommands.RequestKey(order.Id)+" "+part+"/"+count;
 private static string SetBody(PortalServiceOrderRow order,int part,StoreStack[] stacks)=>"Order "+NativeAdminCommands.RequestKey(order.NativeRequestId)+"; Part "+part+"; Items "+string.Join(',',stacks.Select(x=>x.ItemId+":"+x.Count))+".";
 private async Task<ServiceOutcome> DispatchStoreSet(PortalActor actor,PortalServiceOrderRow order,QuoteInfo quote,string frozen,CancellationToken token)
 {
  var context=JsonSerializer.Deserialize<StoreSetContext>(frozen)??throw new InvalidDataException("Invalid Store set order.");
  try{await RequireStoreSource(Realm(order.RealmId)??throw new DemoException("A realm nem található.",404),token,true);var current=await PreviewStoreSet(actor,quote.Request,token);if(current.Context!=frozen||current.Quote.Revision!=quote.Revision||current.Quote.Price!=quote.Price)return new("failed","A szett vagy a karakter adatai megváltoztak. A SHARD-foglalás felszabadult.");}
  catch(DemoException e){return new("failed",e.Message+" A SHARD-foglalás felszabadult.");}
  var realm=Realm(order.RealmId)??throw new DemoException("A realm nem található.",404);if(!uint.TryParse(order.CharacterId,NumberStyles.None,CultureInfo.InvariantCulture,out var guid)||guid==0)throw new InvalidDataException("Invalid Store set recipient.");
  var parts=StoreSetDelivery.Parts(context.Stacks);
  for(var i=0;i<parts.Length;i++)await Soap(realm,$"send items {guid} \"{SetSubject(order,i+1,parts.Length)}\" \"{SetBody(order,i+1,parts[i])}\" {string.Join(' ',parts[i].Select(x=>x.ItemId+":"+x.Count))}",token);
  for(var i=0;i<4;i++){var result=await InspectStoreSet(actor,order,frozen,false,token);if(result.Status=="completed")return result;if(i<3)await Task.Delay(150*(i+1),token);}
  return new("unknown","A teljes szett kézbesítése még nem igazolható. A SHARD-foglalás megmaradt.");
 }
 private async Task<ServiceOutcome> InspectStoreSet(PortalActor actor,PortalServiceOrderRow order,string frozen,bool cancel,CancellationToken token)
 {
  var context=JsonSerializer.Deserialize<StoreSetContext>(frozen)??throw new InvalidDataException("Invalid Store set order.");var realm=Realm(order.RealmId)??throw new DemoException("A realm nem található.",404);await OwnedServiceCharacter(actor,realm,order.CharacterId,token);
  if(cancel)return new("unknown","A megkezdett szettkézbesítés nem vonható vissza automatikusan.");
  var parts=StoreSetDelivery.Parts(context.Stacks);var receipts=new List<string>();var guids=new HashSet<uint>();
  for(var i=0;i<parts.Length;i++)
  {
   var rows=await ReadStoreMail(realm,order.CharacterId!,SetSubject(order,i+1,parts.Length),token);var proof=StoreSetDelivery.Confirm(rows,parts[i],uint.Parse(order.CharacterId!,CultureInfo.InvariantCulture),SetSubject(order,i+1,parts.Length),SetBody(order,i+1,parts[i]));
   if(proof is not null){foreach(var row in rows)if(!guids.Add(row.ItemGuid!.Value))return new("unknown","A teljes szett kézbesítése még nem igazolható. A SHARD-foglalás megmaradt.");receipts.Add(proof);}
  }
  return receipts.Count==parts.Length?new("completed","A teljes szett megérkezett a karakter postaládájába. A SHARD levonva.",string.Join(',',receipts)):new("unknown","A teljes szett kézbesítése még nem igazolható. A SHARD-foglalás megmaradt.");
 }
 private async Task<StoreMailProof[]> ReadStoreMail(NativeRealm realm,string guid,string subject,CancellationToken token)
 {
  await using var connection=await Open(token);await using var query=new MySqlCommand($"SELECT m.id,m.receiver,m.sender,m.subject,m.body,m.money,m.cod,m.messageType,m.stationery,mi.item_guid,ii.itemEntry,ii.count FROM {C(realm)}.mail m LEFT JOIN {C(realm)}.mail_items mi ON mi.mail_id=m.id AND mi.receiver=m.receiver LEFT JOIN {C(realm)}.item_instance ii ON ii.guid=mi.item_guid WHERE m.receiver=@guid AND m.subject=@subject",connection);
  query.Parameters.AddWithValue("@guid",guid);query.Parameters.AddWithValue("@subject",subject);await using var reader=await query.ExecuteReaderAsync(token);var rows=new List<StoreMailProof>();
  while(await reader.ReadAsync(token))rows.Add(new(Convert.ToInt64(reader["id"],CultureInfo.InvariantCulture),Convert.ToUInt32(reader["receiver"],CultureInfo.InvariantCulture),Convert.ToUInt32(reader["sender"],CultureInfo.InvariantCulture),reader["subject"].ToString()??"",reader["body"].ToString()??"",Convert.ToInt64(reader["money"],CultureInfo.InvariantCulture),Convert.ToInt64(reader["cod"],CultureInfo.InvariantCulture),Convert.ToInt32(reader["messageType"],CultureInfo.InvariantCulture),Convert.ToInt32(reader["stationery"],CultureInfo.InvariantCulture),reader.IsDBNull(reader.GetOrdinal("item_guid"))?null:Convert.ToUInt32(reader["item_guid"],CultureInfo.InvariantCulture),reader.IsDBNull(reader.GetOrdinal("itemEntry"))?null:Convert.ToInt32(reader["itemEntry"],CultureInfo.InvariantCulture),reader.IsDBNull(reader.GetOrdinal("count"))?null:Convert.ToInt32(reader["count"],CultureInfo.InvariantCulture)));
  return rows.ToArray();
 }
}
