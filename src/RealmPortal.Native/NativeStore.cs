using System.Globalization;
using System.Text.Json;
using MySqlConnector;
using RealmPortal.Contracts;
using RealmPortal.Native.Persistence;
using RealmPortal.Native.Store;

namespace RealmPortal.Native;

public sealed partial class NativeBackend : IPortalStore
{
 private readonly MySqlStore? storeCatalog;
 private MySqlStore StoreCatalog=>storeCatalog??throw new DemoException("A Store jelenleg nem érhető el.",503);
 private sealed record StoreOwner(CharacterInfo Character,int ClassId,int Race,Dictionary<int,long> Items,HashSet<int> Spells,Dictionary<int,int> Skills);
 private sealed record StorePurchaseContext(string Catalog,int PolicyRevision,string TemplateHash,int ItemId,string Name,int MaxCount,int LearnSpellId);
 private async Task<(NativeRealm Realm,AdminSettings Settings)> StoreRealm(string id,CancellationToken token)
 {
  var realm=options.Realms.FirstOrDefault(x=>x.Id.ToString(CultureInfo.InvariantCulture)==id&&x.Enabled)??throw new DemoException("A realm nem elérhető.",404);
  var settings=(await portalState.ReadConfiguration(token)).Settings;
  if(settings.Realms.FirstOrDefault(x=>x.Id==id)?.Enabled!=true)throw new DemoException("A realm nem elérhető.",404);
  return(realm,settings);
 }
 private static bool StoreCategory(AdminSettings settings,string category)
 {
  var policy=settings.Policies??new();return category switch{"weapon"=>policy.StoreWeapons,"armor"=>policy.StoreArmor,"pet" or "companion"=>policy.StorePets,"mount"=>policy.StoreMounts,"container"=>true,_=>false};
 }
 private async Task<StoreOwner> StoreCharacter(PortalActor actor,NativeRealm realm,string? id,CancellationToken token)
 {
  var c=await OwnedServiceCharacter(actor,realm,id,token);if(c.IsBot)throw new DemoException("Bot számára nem indítható vásárlás.",403);
  var items=new Dictionary<int,long>();var spells=new HashSet<int>();var skills=new Dictionary<int,int>();int classId,race;
  await using var connection=await Open(token);
  await using(var query=new MySqlCommand($"SELECT class,race FROM {C(realm)}.characters WHERE guid=@guid AND account=@account",connection))
  {
   query.Parameters.AddWithValue("@guid",c.Id);query.Parameters.AddWithValue("@account",actor.AccountId);await using var reader=await query.ExecuteReaderAsync(token);
   if(!await reader.ReadAsync(token))throw new DemoException("A karakter nem található.",404);classId=reader.GetInt32("class");race=reader.GetInt32("race");
  }
  await using(var query=new MySqlCommand($"SELECT i.itemEntry,SUM(i.count) amount FROM {C(realm)}.item_instance i WHERE i.owner_guid=@guid OR EXISTS(SELECT 1 FROM {C(realm)}.mail_items m WHERE m.item_guid=i.guid AND m.receiver=@guid) GROUP BY i.itemEntry",connection))
  {
   query.Parameters.AddWithValue("@guid",c.Id);await using var reader=await query.ExecuteReaderAsync(token);while(await reader.ReadAsync(token))items[reader.GetInt32("itemEntry")]=Convert.ToInt64(reader["amount"],CultureInfo.InvariantCulture);
  }
  await using(var query=new MySqlCommand($"SELECT spell FROM {C(realm)}.character_spell WHERE guid=@guid AND disabled=0",connection))
  {
   query.Parameters.AddWithValue("@guid",c.Id);await using var reader=await query.ExecuteReaderAsync(token);while(await reader.ReadAsync(token))spells.Add(reader.GetInt32("spell"));
  }
  await using(var query=new MySqlCommand($"SELECT skill,value FROM {C(realm)}.character_skills WHERE guid=@guid",connection))
  {
   query.Parameters.AddWithValue("@guid",c.Id);await using var reader=await query.ExecuteReaderAsync(token);while(await reader.ReadAsync(token))skills[reader.GetInt32("skill")]=reader.GetInt32("value");
  }
  return new(c,classId,race,items,spells,skills);
 }
 private static string StoreEligibility(StoreTemplate template,StoreOwner? owner)
 {
  if(owner is null)return "Válassz saját célkaraktert.";
  if(owner.Character.Online)return "A vásárlás előtt lépj ki ezzel a karakterrel a játékból.";
  if(template.MaxCount>0&&owner.Items.GetValueOrDefault(template.ItemId)>=template.MaxCount)return "Ebből a Unique itemből már elérted a korlátot.";
  if(template.Category is "mount" or "pet" or "companion")
  {
   if(template.LearnSpellId<=0)return "A tanulható pet vagy mount spell még nem igazolt.";
   if(owner.Spells.Contains(template.LearnSpellId))return "Ezt a petet vagy mountot már ismeri a karakter.";
   if(!template.LevelClassUsable(owner.Character.Level,owner.ClassId)||template.Races>0&&(template.Races&(1L<<(owner.Race-1)))==0||template.RequiredSkill>0&&owner.Skills.GetValueOrDefault(template.RequiredSkill)<template.RequiredSkillRank||template.RequiredSpell>0&&!owner.Spells.Contains(template.RequiredSpell))return "A pet vagy mount tanulási feltételei még nem teljesülnek.";
  }
  return "";
 }
 public async Task<StorePage> GetStoreAsync(PortalActor actor,StoreQuery query,CancellationToken token=default)
 {
  actor=await GetSessionAsync(actor,token);query=StorePricing.Validate(query);var(realm,settings)=await StoreRealm(query.RealmId,token);
  var status=await StoreCatalog.ItemAsync(query.RealmId,0,token);
  if(!status.Policy.Enabled||!options.EnableAdminActions)return new([],0,1,query.PageSize,1,status.Version,false);
  var owner=query.CharacterId is null?null:await StoreCharacter(actor,realm,query.CharacterId,token);
  var data=await StoreCatalog.PageAsync(query,false,owner?.Character.Level,owner?.ClassId,token,StoreTaxonomy.Categories.Where(x=>StoreCategory(settings,x)).ToArray());var enabled=data.Policy.Enabled&&options.EnableAdminActions;
  if(!enabled)return new([],0,1,query.PageSize,1,data.Version,false);
  var fresh=await StoreSourceReady(realm,token);
  var rows=data.Rows.Select(row=>
  {
   var product=MySqlStore.Product(row);var reason=!fresh?"A Store kínálata frissül. Próbáld újra.":!StoreCategory(settings,row.Category)?"Ez a kategória jelenleg szünetel.":StoreEligibility(MySqlStore.Template(row),owner);
   return reason.Length==0?product:product with{CanBuy=false,Reason=reason};
  }).ToArray();
  return new(rows,data.Total,data.Page,query.PageSize,data.Pages,data.Version,true,PolicyRevision:data.Policy.Revision,Qualities:StoreRuleEngine.Qualities(data.Policy),Refreshing:!fresh);
 }
 public async Task<StoreAdministration> GetStoreAdministrationAsync(PortalActor actor,string realm,CancellationToken token=default)
 {
  actor=await GetSessionAsync(actor,token);await AdminRealm(actor,realm,token);return await StoreCatalog.AdministrationAsync(realm,token);
 }
 public async Task<StoreReviewPage> GetStoreReviewAsync(PortalActor actor,StoreQuery query,CancellationToken token=default)
 {
  actor=await GetSessionAsync(actor,token);await AdminRealm(actor,query.RealmId,token);var(_,settings)=await StoreRealm(query.RealmId,token);var data=await StoreCatalog.PageAsync(query,true,null,null,token,StoreTaxonomy.Categories.Where(x=>StoreCategory(settings,x)).ToArray());
  return new(data.Rows.Select(x=>new StoreReviewProduct(MySqlStore.Product(x),MySqlStore.State(x),x.PriceOverride,x.Disabled,x.SourceEvidence)).ToArray(),data.Total,data.Page,query.PageSize,data.Pages);
 }
 public async Task<StoreAdministration> RefreshStoreAsync(PortalActor actor,string realm,int expectedRevision,CancellationToken token=default)
 {
  actor=await GetSessionAsync(actor,token);var native=await AdminRealm(actor,realm,token);
  var fingerprint=await CurrentStoreSource(native,token,true);
  var imported=await new StoreImporter(Open,native.WorldDatabase,new StoreMetadata(options.DbcRoot)).ReadAsync(realm,token);
  if(fingerprint!=await CurrentStoreSource(native,token,true))throw new DemoException("A Store forrásai frissítés közben megváltoztak.",409);
  await StoreCatalog.ReplaceAsync(realm,expectedRevision,imported,actor.Name,time.GetUtcNow().UtcTicks,token,fingerprint);return await StoreCatalog.AdministrationAsync(realm,token);
 }
 public async Task<StoreAdministration> SaveStorePolicyAsync(PortalActor actor,string realm,StorePolicy policy,CancellationToken token=default)
 {
  actor=await GetSessionAsync(actor,token);await AdminRealm(actor,realm,token);await StoreCatalog.SavePolicyAsync(realm,policy,actor.Name,time.GetUtcNow().UtcTicks,token);return await StoreCatalog.AdministrationAsync(realm,token);
 }
 public async Task<StoreAdministration> SaveStoreItemAsync(PortalActor actor,string realm,StoreItemUpdate update,CancellationToken token=default)
 {
  actor=await GetSessionAsync(actor,token);await AdminRealm(actor,realm,token);await StoreCatalog.SaveItemAsync(realm,update,actor.Name,time.GetUtcNow().UtcTicks,token);return await StoreCatalog.AdministrationAsync(realm,token);
 }
 private async Task<ServicePreview> PreviewStore(PortalActor actor,QuoteRequest request,CancellationToken token)
 {
  if(request.FastForward is not null||request.Profession is not null||request.AdminAction is not null||!int.TryParse(request.ProductId,NumberStyles.None,CultureInfo.InvariantCulture,out var id)||id<=0)throw new DemoException("Válassz pontos Store-tételt.");
  var(realm,settings)=await StoreRealm(request.RealmId,token);var data=await StoreCatalog.ItemAsync(request.RealmId,id,token);
  await RequireStoreSource(realm,token);
  var row=data.Item??throw new DemoException("A Store-tétel nem található.",404);var template=MySqlStore.Template(row);
  if(template.Stack==0||template.ItemId<=0||template.Quality is <0 or >7)throw new DemoException("A tárgy natív adatai ellenőrzést igényelnek.",409);
  var product=MySqlStore.Product(row,data.Policy.Enabled&&options.EnableAdminActions&&StoreCategory(settings,template.Category));
  if(!product.CanBuy)throw new DemoException(product.Reason,409);
  var owner=await StoreCharacter(actor,realm,request.CharacterId,token);var reason=StoreEligibility(template,owner);if(reason.Length>0)throw new DemoException(reason,409);
  await Soap(realm,"server info",token);
  await ValidateStoreLiveTemplate(realm,template,token);
  var context=new StorePurchaseContext(data.Version,data.Policy.Revision,template.Fingerprint,id,template.Name,template.MaxCount,template.LearnSpellId);
  var details=new List<string>{template.Name+" · ItemID "+id+" · 1",product.Source,template.BindingName,"A tárgy a kiválasztott karakter játékbeli postaládájába érkezik.","A SHARD csak igazolt kézbesítés után kerül levonásra."};
  if(!template.LevelClassUsable(owner.Character.Level,owner.ClassId))details.Add("A tárgy jelenleg nem szint/kaszt szerint használható; a vásárlás nem oldja fel a használati feltételeket.");
  if(template.RequiredSkill>0)details.Add("Required skill "+template.RequiredSkill+" · "+template.RequiredSkillRank);
  if(template.ReputationFaction>0)details.Add("Required reputation "+template.ReputationFaction+" · rank "+template.ReputationRank);
  var quote=new QuoteInfo("","store",template.Name,request.RealmId,owner.Character.Id,owner.Character.Name,owner.Character.Revision,product.Price!,DateTimeOffset.MinValue,details.ToArray(),request);
  return new(quote,JsonSerializer.Serialize(context),settings.Revision,"character:"+request.RealmId+":"+owner.Character.Id);
 }
 private async Task ValidateStoreLiveTemplate(NativeRealm realm,StoreTemplate template,CancellationToken token)
 {
  await using(var connection=await Open(token))
  {
   await using var query=new MySqlCommand($"SELECT {string.Join(',',StoreImporter.TemplateColumns.Concat(["Flags","FlagsExtra","BuyPrice","BuyCount"]).Select(x=>NativeOptions.Identifier(x)))} FROM {NativeOptions.Identifier(realm.WorldDatabase)}.item_template WHERE entry=@id",connection);query.Parameters.AddWithValue("@id",template.ItemId);await using var reader=await query.ExecuteReaderAsync(token);
   if(!await reader.ReadAsync(token)||StoreImporter.NativeHash(reader)!=template.NativeHash||Convert.ToUInt32(reader["Flags"],CultureInfo.InvariantCulture)!=template.Flags||Convert.ToUInt32(reader["FlagsExtra"],CultureInfo.InvariantCulture)!=template.FlagsExtra||Convert.ToInt64(reader["BuyPrice"],CultureInfo.InvariantCulture)!=template.BuyPrice||Convert.ToInt32(reader["BuyCount"],CultureInfo.InvariantCulture)!=template.BuyCount||!StoreContentRules.Safe(template.Quality,template.Name,template.Flags,template.FlagsExtra))throw new DemoException("A tárgy adatai megváltoztak; az admin frissítse a katalógust.",409);
  }
 }
 private static string MailSubject(PortalServiceOrderRow order)=>"RealmPortal Store "+NativeAdminCommands.RequestKey(order.Id);
 private static string MailBody(PortalServiceOrderRow order,StorePurchaseContext context)=>"Order "+NativeAdminCommands.RequestKey(order.NativeRequestId)+"; ItemID "+context.ItemId+"; Quantity 1.";
 private async Task<ServiceOutcome> DispatchStore(PortalActor actor,PortalServiceOrderRow order,QuoteInfo quote,string frozen,CancellationToken token)
 {
  var context=JsonSerializer.Deserialize<StorePurchaseContext>(frozen)??throw new InvalidDataException("Invalid store order.");
  NativeRealm realm;
  try
  {
   var current=await StoreRealm(order.RealmId,token);realm=current.Realm;var row=await StoreCatalog.ItemAsync(order.RealmId,context.ItemId,token);
   await RequireStoreSource(realm,token,true);
   if(row.Item is null||!row.Policy.Enabled||!options.EnableAdminActions||row.Policy.Revision!=context.PolicyRevision||row.Version!=context.Catalog||row.Item.Price!=quote.Price||row.Item.Disabled||MySqlStore.State(row.Item)!="approved"||MySqlStore.Template(row.Item).Fingerprint!=context.TemplateHash||!StoreCategory(current.Settings,row.Item.Category)||!MySqlStore.Eligible(row.Item)||!row.Item.Included)return new("failed","A Store beállítása megváltozott; nem indult kézbesítés. A SHARD-foglalás felszabadult.");
   await ValidateStoreLiveTemplate(realm,MySqlStore.Template(row.Item),token);
  }
  catch(DemoException e){return new("failed",e.Message+" A SHARD-foglalás felszabadult.");}
  var owner=await StoreCharacter(actor,realm,order.CharacterId,token);
  if(owner.Character.Online||owner.Character.Revision!=quote.Revision)return new("failed","A karakter állapota megváltozott; nem indult kézbesítés. A SHARD-foglalás felszabadult.");
  if(context.MaxCount>0&&owner.Items.GetValueOrDefault(context.ItemId)>=context.MaxCount||context.LearnSpellId>0&&owner.Spells.Contains(context.LearnSpellId))return new("failed","A karakter már rendelkezik a megvásárolni kívánt tartalommal. A SHARD-foglalás felszabadult.");
  // The parser accepts a numeric GUID, so a concurrent rename cannot redirect the parcel.
  if(!uint.TryParse(order.CharacterId,NumberStyles.None,CultureInfo.InvariantCulture,out var guid)||guid==0)throw new InvalidDataException("Invalid store recipient.");
  await Soap(realm,$"send items {guid} \"{MailSubject(order)}\" \"{MailBody(order,context)}\" {context.ItemId}:1",token);
  for(var i=0;i<4;i++){var result=await InspectStore(actor,order,frozen,false,token);if(result.Status=="completed")return result;if(i<3)await Task.Delay(150*(i+1),token);}
  return new("unknown","A kézbesítés még nem igazolható. A SHARD foglalásban marad; a rendszer nem küldi újra a tárgyat.");
 }
 private async Task<ServiceOutcome> InspectStore(PortalActor actor,PortalServiceOrderRow order,string frozen,bool cancel,CancellationToken token)
 {
  var context=JsonSerializer.Deserialize<StorePurchaseContext>(frozen)??throw new InvalidDataException("Invalid store order.");var realm=Realm(order.RealmId)??throw new DemoException("A realm nem található.",404);
  await OwnedServiceCharacter(actor,realm,order.CharacterId,token);
  if(cancel)return new("unknown","A megkezdett kézbesítés nem vonható vissza automatikusan. Ellenőrizd a rendelés állapotát.");
  await using var connection=await Open(token);
  await using var query=new MySqlCommand($"SELECT m.id,m.receiver,m.sender,m.subject,m.body,m.money,m.cod,m.messageType,m.stationery,mi.item_guid,ii.itemEntry,ii.count FROM {C(realm)}.mail m LEFT JOIN {C(realm)}.mail_items mi ON mi.mail_id=m.id AND mi.receiver=m.receiver LEFT JOIN {C(realm)}.item_instance ii ON ii.guid=mi.item_guid WHERE m.receiver=@guid AND m.subject=@subject",connection);
  query.Parameters.AddWithValue("@guid",order.CharacterId);query.Parameters.AddWithValue("@subject",MailSubject(order));await using var reader=await query.ExecuteReaderAsync(token);
  var rows=new List<StoreMailProof>();
  while(await reader.ReadAsync(token))
  {
   rows.Add(new(Convert.ToInt64(reader["id"],CultureInfo.InvariantCulture),Convert.ToUInt32(reader["receiver"],CultureInfo.InvariantCulture),Convert.ToUInt32(reader["sender"],CultureInfo.InvariantCulture),reader["subject"].ToString()??"",reader["body"].ToString()??"",Convert.ToInt64(reader["money"],CultureInfo.InvariantCulture),Convert.ToInt64(reader["cod"],CultureInfo.InvariantCulture),Convert.ToInt32(reader["messageType"],CultureInfo.InvariantCulture),Convert.ToInt32(reader["stationery"],CultureInfo.InvariantCulture),reader.IsDBNull(reader.GetOrdinal("item_guid"))?null:Convert.ToUInt32(reader["item_guid"],CultureInfo.InvariantCulture),reader.IsDBNull(reader.GetOrdinal("itemEntry"))?null:Convert.ToInt32(reader["itemEntry"],CultureInfo.InvariantCulture),reader.IsDBNull(reader.GetOrdinal("count"))?null:Convert.ToInt32(reader["count"],CultureInfo.InvariantCulture)));
  }
  var mail=StoreDelivery.Confirm(rows,uint.Parse(order.CharacterId!,CultureInfo.InvariantCulture),MailSubject(order),MailBody(order,context),context.ItemId);
  return mail is not null?new("completed","A tárgy megérkezett a karakter játékbeli postaládájába. A SHARD levonva.",mail):new("unknown","A kézbesítés még nem igazolható. A SHARD-foglalás megmaradt.");
 }
}
