using System.Globalization;
using MySqlConnector;
using RealmPortal.Native.Persistence;

namespace RealmPortal.Native.Store;

/// <summary>Reads realm source data only. It never writes game tables or treats item level as provenance.</summary>
public sealed class StoreImporter(Func<CancellationToken,Task<MySqlConnection>> open,string world,StoreMetadata metadata)
{
 public static readonly string[] TemplateColumns="entry,name,class,subclass,Quality,InventoryType,ItemLevel,RequiredLevel,AllowableClass,AllowableRace,RequiredSkill,RequiredSkillRank,requiredspell,RequiredReputationFaction,RequiredReputationRank,maxcount,stackable,bonding,startquest,spellid_1,spellid_2,spellid_3,spellid_4,spellid_5,spelltrigger_1,spelltrigger_2,spelltrigger_3,spelltrigger_4,spelltrigger_5".Split(',');
 public static string NativeHash(MySqlDataReader row)=>Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(System.Text.Json.JsonSerializer.Serialize(TemplateColumns.Select(c=>Convert.ToString(row[c],CultureInfo.InvariantCulture)).ToArray()))));
 private readonly string db=NativeOptions.Identifier(world);
 private sealed record RawItem(StoreTemplate Template,int StartQuest,int[] Spells,int[] Triggers);
 public async Task<PortalStoreItemRow[]> ReadAsync(string realm,CancellationToken token)
 {
  var rules=new List<StoreAcquisition>();var items=new Dictionary<int,RawItem>();var costs=new Dictionary<int,List<StoreVendorCost>>();
  await using var connection=await open(token);
  await using var transaction=await connection.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead,token);
  async Task Rows(string sql,Action<MySqlDataReader> read)
  {
   await using var command=new MySqlCommand(sql,connection,transaction){CommandTimeout=90};await using var reader=await command.ExecuteReaderAsync(token);
   while(await reader.ReadAsync(token)){token.ThrowIfCancellationRequested();read(reader);}
  }
  static int N(MySqlDataReader row,string column)=>Convert.ToInt32(row[column],CultureInfo.InvariantCulture);
  static long L(MySqlDataReader row,string column)=>Convert.ToInt64(row[column],CultureInfo.InvariantCulture);
  void Rule(string target,string[] dependencies,string proof,bool excluded=false,RealmPortal.Contracts.StoreOrigin? origin=null)=>rules.Add(new(target,dependencies,proof,excluded,origin));
  RealmPortal.Contracts.StoreOrigin MapOrigin(int map){map=StoreScriptSources.ContextMap(map);var m=metadata.Maps.GetValueOrDefault(map);return new(metadata.Maps.ContainsKey(map)?m.Type switch{0=>"world",1=>"dungeon",2=>"raid",3 or 4=>"pvp",_=>"other"}:"other",map,string.IsNullOrEmpty(m.Name)?"Map "+map:m.Name);}
  var conditions=new HashSet<(int Type,int Group,int Entry)>();
  await Rows($"SELECT DISTINCT SourceTypeOrReferenceId,SourceGroup,SourceEntry FROM {db}.conditions WHERE SourceTypeOrReferenceId>0",r=>conditions.Add((N(r,"SourceTypeOrReferenceId"),N(r,"SourceGroup"),N(r,"SourceEntry"))));
  string[] Guards(int type,int group,int entry)=>conditions.Contains((type,group,entry))?["review-condition:"+type+":"+group+":"+entry]:[];
  await Rows($"SELECT entry,name,class,subclass,Quality,InventoryType,ItemLevel,RequiredLevel,AllowableClass,AllowableRace,RequiredSkill,RequiredSkillRank,requiredspell,RequiredReputationFaction,RequiredReputationRank,maxcount,stackable,bonding,startquest,spellid_1,spellid_2,spellid_3,spellid_4,spellid_5,spelltrigger_1,spelltrigger_2,spelltrigger_3,spelltrigger_4,spelltrigger_5,Flags,FlagsExtra,BuyPrice,BuyCount FROM {db}.item_template ORDER BY entry",r=>
  {
   var id=N(r,"entry");var cls=N(r,"class");var sub=N(r,"subclass");var inventory=N(r,"InventoryType");
   var spells=Enumerable.Range(1,5).Select(x=>N(r,"spellid_"+x)).ToArray();var triggers=Enumerable.Range(1,5).Select(x=>N(r,"spelltrigger_"+x)).ToArray();
   var category=cls==2&&inventory>0?"weapon":cls==4&&inventory>0?"armor":cls==1?"container":cls==15&&sub==2?"companion":cls==15&&sub==5?"mount":"";
   items[id]=new(new(id,r.GetString("name"),cls,sub,N(r,"Quality"),inventory,N(r,"ItemLevel"),N(r,"RequiredLevel"),L(r,"AllowableClass"),L(r,"AllowableRace"),N(r,"RequiredSkill"),N(r,"RequiredSkillRank"),N(r,"requiredspell"),N(r,"RequiredReputationFaction"),N(r,"RequiredReputationRank"),N(r,"maxcount"),N(r,"stackable"),N(r,"bonding"),metadata.Learned(spells,triggers),category,[],NativeHash(r),Convert.ToUInt32(r["Flags"],CultureInfo.InvariantCulture),Convert.ToUInt32(r["FlagsExtra"],CultureInfo.InvariantCulture),L(r,"BuyPrice"),N(r,"BuyCount")),N(r,"startquest"),spells,triggers);
  });
  if(items.Count>200000)throw new InvalidDataException("The realm item catalog is too large.");
  var creatureTemplates=new Dictionary<int,(int Loot,int Pick,int Skin,int[] Difficulty)>();
  var creatureNames=new Dictionary<int,string>();var lootNames=new Dictionary<string,string>(StringComparer.Ordinal);
  await Rows($"SELECT entry,name,lootid,pickpocketloot,skinloot,difficulty_entry_1,difficulty_entry_2,difficulty_entry_3 FROM {db}.creature_template",r=>{creatureNames[N(r,"entry")]=r.GetString("name");creatureTemplates[N(r,"entry")]=(N(r,"lootid"),N(r,"pickpocketloot"),N(r,"skinloot"),Enumerable.Range(1,3).Select(x=>N(r,"difficulty_entry_"+x)).Where(x=>x>0).ToArray());});
  rules.AddRange(await StoreScriptSources.ReadAsync(connection,transaction,world,creatureTemplates.Keys,token));
  await Rows($"SELECT DISTINCT id,map FROM {db}.creature",r=>Rule("npc:"+N(r,"id"),[],"Creature "+N(r,"id")+" · Map "+N(r,"map"),StoreScriptSources.Excluded(N(r,"map")),MapOrigin(N(r,"map"))));
  foreach(var (id,value) in creatureTemplates)
  {
   foreach(var child in value.Difficulty)Rule("npc:"+child,["npc:"+id],"Creature difficulty "+child);
   foreach(var (kind,loot) in new[]{("creature",value.Loot),("pickpocketing",value.Pick),("skinning",value.Skin)})if(loot>0){Rule(kind+":"+loot,["npc:"+id],"Loot · "+creatureNames[id]);lootNames.TryAdd(kind+":"+loot,"Loot · "+creatureNames[id]);}
  }
  await Rows($"SELECT DISTINCT id,map FROM {db}.gameobject",r=>Rule("go:"+N(r,"id"),[],"GameObject "+N(r,"id")+" · Map "+N(r,"map"),StoreScriptSources.Excluded(N(r,"map")),MapOrigin(N(r,"map"))));
  await Rows($"SELECT entry,name,type,Data1 FROM {db}.gameobject_template WHERE type IN (3,25)",r=>{if(N(r,"Data1")>0){Rule("gameobject:"+N(r,"Data1"),["go:"+N(r,"entry")],"Loot · "+r.GetString("name"));lootNames.TryAdd("gameobject:"+N(r,"Data1"),"Loot · "+r.GetString("name"));}});
  foreach(var kind in new[]{"creature","gameobject","pickpocketing","skinning","item","spell"})
  {
   await Rows($"SELECT Entry,Item,Reference,Chance,GroupId,LootMode FROM {db}.{kind}_loot_template WHERE LootMode<>0",r=>
   {
    var reference=N(r,"Reference");var entry=N(r,"Entry");var item=N(r,"Item");
    var node=(kind=="spell"?"spell-loot":kind)+":"+entry;
    if(reference>0)Rule("reference:"+reference,new[]{node}.Concat(Guards(kind switch{"creature"=>1,"gameobject"=>4,"pickpocketing"=>8,"skinning"=>11,"item"=>5,_=>12},entry,item)).ToArray(),"");
    else if(item>0&&(Convert.ToDouble(r["Chance"],CultureInfo.InvariantCulture)>0||N(r,"GroupId")>0))Rule("item:"+item,new[]{node}.Concat(Guards(kind switch{"creature"=>1,"gameobject"=>4,"pickpocketing"=>8,"skinning"=>11,"item"=>5,_=>12},entry,item)).ToArray(),lootNames.GetValueOrDefault(node,kind=="item"?"Loot · "+items.GetValueOrDefault(entry)?.Template.Name:"Loot"));
   });
  }
  await Rows($"SELECT Entry,Item,Reference,Chance,GroupId,LootMode FROM {db}.reference_loot_template WHERE LootMode<>0",r=>
  {
   var reference=N(r,"Reference");var entry=N(r,"Entry");var item=N(r,"Item");
   if(reference>0)Rule("reference:"+reference,new[]{"reference:"+entry}.Concat(Guards(10,entry,item)).ToArray(),"");
   else if(item>0&&(Convert.ToDouble(r["Chance"],CultureInfo.InvariantCulture)>0||N(r,"GroupId")>0))Rule("item:"+item,new[]{"reference:"+entry}.Concat(Guards(10,entry,item)).ToArray(),"");
  });
  foreach(var (area,map) in metadata.Areas)Rule("fishing:"+area,[],"Fishing · Area "+area+" · Map "+map,StoreScriptSources.Excluded(map),new("fishing",map,metadata.AreaNames.GetValueOrDefault(area,"Fishing")));
  await Rows($"SELECT Entry,Item,Reference,Chance,GroupId FROM {db}.fishing_loot_template WHERE LootMode<>0",r=>
  {
   var entry=N(r,"Entry");var reference=N(r,"Reference");var item=N(r,"Item");
   if(reference>0)Rule("reference:"+reference,new[]{"fishing:"+entry}.Concat(Guards(3,entry,item)).ToArray(),"Fishing · "+metadata.AreaNames.GetValueOrDefault(entry,"—"));
   else if(item>0&&(Convert.ToDouble(r["Chance"],CultureInfo.InvariantCulture)>0||N(r,"GroupId")>0))Rule("item:"+item,new[]{"fishing:"+entry}.Concat(Guards(3,entry,item)).ToArray(),"Fishing · "+metadata.AreaNames.GetValueOrDefault(entry,"—"));
  });
  // These emblem types have pre-ICC acquisition routes; a vendor's other required items still need proof.
  foreach(var badge in new[]{29434,40752,40753,45624,47241,49426})Rule("item:"+badge,[],"Pre-ICC emblem currency");
  await Rows($"SELECT entry,item,ExtendedCost FROM {db}.npc_vendor WHERE item>0",r=>
  {
   var id=N(r,"item");var extended=N(r,"ExtendedCost");var origin=new RealmPortal.Contracts.StoreOrigin("vendor",Copper:items.GetValueOrDefault(id)?.Template.BuyPrice.ToString(CultureInfo.InvariantCulture)??"0");var needs=new List<string>{"npc:"+N(r,"entry")};needs.AddRange(Guards(23,N(r,"entry"),id));
   if(extended!=0)
   {
    if(!metadata.Costs.TryGetValue(extended,out var cost))needs.Add("unknown-cost:"+extended);
    else
    {
     var triumph=0;var frost=0;var other=cost.OtherCurrency;
     for(var i=0;i<5;i++)if(cost.Items[i]>0&&cost.Counts[i]>0)
     {
      needs.Add("item:"+cost.Items[i]);if(cost.Items[i]==47241)triumph+=cost.Counts[i];else if(cost.Items[i]==49426)frost+=cost.Counts[i];else other=true;
     }
     origin=origin with{Kind=triumph>0?"eot":frost>0?"eof":"vendor",Triumph=triumph,Frost=frost,OtherCost=other};
     if(!costs.TryGetValue(id,out var values))costs[id]=values=[];values.Add(new(triumph,frost,other));
    }
   }
   Rule("item:"+id,needs.ToArray(),"Vendor · "+creatureNames.GetValueOrDefault(N(r,"entry"),"—"),origin:origin);
  });
  // Quest objective and item prerequisites prevent an outside quest giver from admitting ICC-dependent rewards.
  var questPrerequisites=new Dictionary<int,int>();
  await Rows($"SELECT ID,PrevQuestID FROM {db}.quest_template_addon WHERE PrevQuestID<>0",r=>questPrerequisites[N(r,"ID")]=N(r,"PrevQuestID"));
  var givers=new Dictionary<int,List<string>>();
  foreach(var (table,prefix) in new[]{("creature_queststarter","npc:"),("gameobject_queststarter","go:")})
   await Rows($"SELECT id,quest FROM {db}.{table}",r=>{var quest=N(r,"quest");if(!givers.TryGetValue(quest,out var list))givers[quest]=list=[];list.Add(prefix+N(r,"id"));});
  foreach(var item in items.Values.Where(x=>x.StartQuest>0)){if(!givers.TryGetValue(item.StartQuest,out var list))givers[item.StartQuest]=list=[];list.Add("item:"+item.Template.ItemId);}
  await Rows($"SELECT ID,LogTitle,RequiredNpcOrGo1,RequiredNpcOrGo2,RequiredNpcOrGo3,RequiredNpcOrGo4,RequiredItemId1,RequiredItemId2,RequiredItemId3,RequiredItemId4,RequiredItemId5,RequiredItemId6,RewardItem1,RewardItem2,RewardItem3,RewardItem4,RewardChoiceItemID1,RewardChoiceItemID2,RewardChoiceItemID3,RewardChoiceItemID4,RewardChoiceItemID5,RewardChoiceItemID6,RewardSpell FROM {db}.quest_template",r=>
  {
   var quest=N(r,"ID");var needs=new List<string>();
   needs.AddRange(Guards(19,0,quest));
   for(var i=1;i<=4;i++){var objective=N(r,"RequiredNpcOrGo"+i);if(objective!=0)needs.Add((objective>0?"npc:":"go:")+Math.Abs(objective));}
   for(var i=1;i<=6;i++)if(N(r,"RequiredItemId"+i)>0)needs.Add("item:"+N(r,"RequiredItemId"+i));
   if(questPrerequisites.TryGetValue(quest,out var previous))needs.Add(previous>0?"quest:"+previous:"review-quest-dependency:"+quest);
   foreach(var giver in givers.GetValueOrDefault(quest)??[])Rule("quest:"+quest,needs.Append(giver).ToArray(),"Quest "+quest);
   foreach(var column in Enumerable.Range(1,4).Select(x=>"RewardItem"+x).Concat(Enumerable.Range(1,6).Select(x=>"RewardChoiceItemID"+x)))if(N(r,column)>0)Rule("item:"+N(r,column),["quest:"+quest],"Quest · "+r.GetString("LogTitle"),origin:new("quest",Label:r.GetString("LogTitle")));
   if(N(r,"RewardSpell")>0)Rule("spell:"+N(r,"RewardSpell"),["quest:"+quest],"Quest spell "+quest);
  });
  await Rows($"SELECT CreatureId,TrainerId FROM {db}.creature_default_trainer",r=>Rule("trainer:"+N(r,"TrainerId"),["npc:"+N(r,"CreatureId")],"Trainer "+N(r,"CreatureId")));
  await Rows($"SELECT TrainerId,SpellId,ReqAbility1,ReqAbility2,ReqAbility3 FROM {db}.trainer_spell",r=>
  {
   var spell=N(r,"SpellId");if(spell<=0)return;var needs=new List<string>{"trainer:"+N(r,"TrainerId")};
   for(var i=1;i<=3;i++)if(N(r,"ReqAbility"+i)>0)needs.Add("spell:"+N(r,"ReqAbility"+i));needs.AddRange(Guards(17,0,spell));
   Rule("spell:"+spell,needs.ToArray(),"Trainer · Spell "+spell);
  });
  await Rows($"SELECT spellId,reqSpell FROM {db}.skill_discovery_template WHERE chance>0",r=>Rule("spell:"+N(r,"spellId"),[N(r,"reqSpell")>0?"spell:"+N(r,"reqSpell"):"review-discovery:"+N(r,"spellId")],"Discovery · Spell "+N(r,"spellId")));
  foreach(var item in items.Values)
  {
   if(item.Template.LearnSpellId>0)Rule("spell:"+item.Template.LearnSpellId,["item:"+item.Template.ItemId],"Recipe or collection item "+item.Template.ItemId);
  }
  foreach(var spell in metadata.Spells.Values)
  {
   if(spell.Reagents.Length>0)Rule("spell-loot:"+spell.Id,spell.Reagents.Select(x=>"item:"+x).Append("spell:"+spell.Id).ToArray(),"Crafting · "+spell.Name,origin:new("crafting",Label:spell.Name));
   for(var i=0;i<3;i++)
   {
    if(spell.Effects[i]==36&&spell.Triggers[i]>0)Rule("spell:"+spell.Triggers[i],["spell:"+spell.Id],"Learn spell "+spell.Id);
    if(spell.Effects[i] is 24 or 157&&spell.Items[i]>0)Rule("item:"+spell.Items[i],spell.Reagents.Select(x=>"item:"+x).Append("spell:"+spell.Id).ToArray(),"Crafting · "+spell.Name,origin:new("crafting",Label:spell.Name));
   }
  }
  await transaction.CommitAsync(token);var resolved=StoreSources.Resolve(rules);
  return items.Values.Where(x=>x.Template.Category.Length>0&&RealmPortal.Contracts.StoreContentRules.Safe(x.Template.Quality,x.Template.Name,x.Template.Flags,x.Template.FlagsExtra)).Select(x=>
  {
   var template=x.Template with{Costs=costs.GetValueOrDefault(x.Template.ItemId)?.Distinct().OrderBy(c=>c.Triumph).ThenBy(c=>c.Frost).ThenBy(c=>c.OtherItems).ToArray()??[]};
   var proof=resolved.GetValueOrDefault("item:"+template.ItemId,new("review","A Pre-ICC eredet még nem igazolt."));
   if(template.Category is "pet" or "companion" or "mount"&&template.LearnSpellId==0)proof=new("review","A tanulható pet vagy mount spell még nem igazolt.");
   template=template with{Origins=proof.Origins??[]};
   return new PortalStoreItemRow{Subclass=template.Subclass,SourceMask=(proof.Origins??[]).Aggregate(0,(mask,o)=>mask|RealmPortal.Contracts.StoreTaxonomy.Mask(o.Kind)),RealmId=realm,ItemId=template.ItemId,Name=template.Name,Category=template.Category,Slot=template.Slot,Quality=template.Quality,ItemLevel=template.ItemLevel,RequiredLevel=template.RequiredLevel,ClassMask=template.Classes,State=proof.State,Source=proof.Description,TemplateJson=System.Text.Json.JsonSerializer.Serialize(template)};
  }).ToArray();
 }
}
