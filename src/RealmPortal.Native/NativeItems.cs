using System.Globalization;
using MySqlConnector;
using RealmPortal.Contracts;
namespace RealmPortal.Native;

public sealed partial class NativeBackend
{
    private static readonly string[] SlotNames=["Head","Neck","Shoulder","Shirt","Chest","Waist","Legs","Feet","Wrist","Hands","Finger 1","Finger 2","Trinket 1","Trinket 2","Back","Main Hand","Off Hand","Ranged","Tabard"];
    private static readonly int[] SheetOrder=[0,1,2,14,4,3,18,8,9,5,6,7,10,11,12,13,15,16,17];
    private static readonly Dictionary<int,string> StatNames=new(){{0,"Mana"},{1,"Health"},{3,"Agility"},{4,"Strength"},{5,"Intellect"},{6,"Spirit"},{7,"Stamina"},{12,"Defense Rating"},{13,"Dodge Rating"},{14,"Parry Rating"},{15,"Block Rating"},{31,"Hit Rating"},{32,"Critical Strike Rating"},{35,"Resilience"},{36,"Haste Rating"},{37,"Expertise Rating"},{38,"Attack Power"},{39,"Ranged Attack Power"},{43,"Mana Regeneration"},{44,"Armor Penetration Rating"},{45,"Spell Power"},{46,"Health Regeneration"},{47,"Spell Penetration"},{48,"Block Value"}};
    private static ItemInfo ReadItem(MySqlDataReader row,NativeRealm realm)
    {
        var id=row.GetInt32("entry");var inventory=row.GetInt32("InventoryType");var slot=inventory switch{1=>0,2=>1,3=>2,4=>3,5 or 20=>4,6=>5,7=>6,8=>7,9=>8,10=>9,11=>10,12=>12,16=>14,13 or 17 or 21=>15,14 or 22 or 23=>16,15 or 25 or 26 or 28=>17,19=>18,_=>-1};
        var stats=new List<ItemStat>();for(var i=1;i<=10;i++){var value=row.GetInt32("stat_value"+i);if(value!=0)stats.Add(new(StatNames.GetValueOrDefault(row.GetInt32("stat_type"+i),"Stat "+row.GetInt32("stat_type"+i)),(value>0?"+":"")+value.ToString(CultureInfo.InvariantCulture)));}
        if(row.GetInt32("armor")>0)stats.Add(new("Armor",row.GetInt32("armor").ToString(CultureInfo.InvariantCulture)));
        var sockets=new List<string>();for(var i=1;i<=3;i++){var color=row.GetInt32("socketColor_"+i);if(color!=0)sockets.Add(color switch{1=>"Meta",2=>"Red",4=>"Yellow",8=>"Blue",_=>"Prismatic"});}
        var category=row.GetInt32("class")==2?"weapon":inventory is 14 or 22?"shield":slot is 1 or 10 or 11 or 12 or 13?"jewelry":"armor";
        return new(realm.Id+"-"+id,id,row.GetString("name"),row.GetInt32("Quality"),slot>=0?SlotNames[slot]:"Item",slot,row.GetInt32("ItemLevel"),row.GetInt32("RequiredLevel"),row.GetInt32("bonding") switch{1=>"Binds when picked up",2=>"Binds when equipped",3=>"Binds when used",4 or 5=>"Quest Item",_=>"Not bound"},"Realm "+realm.Id+" · item_template",category,id,stats.ToArray(),sockets.ToArray(),"",row.GetString("description"),false);
    }
    private async Task<Dictionary<int,ItemInfo>> Items(NativeRealm realm,IEnumerable<int> itemIds,CancellationToken token)
    {
        var ids=itemIds.Distinct().ToArray();if(ids.Length==0)return new();
        await using var connection=await Open(token);await using var command=new MySqlCommand($"SELECT * FROM {W(realm)}.item_template WHERE entry IN ("+string.Join(',',ids.Select((_,i)=>"@item"+i))+")",connection);
        for(var i=0;i<ids.Length;i++)command.Parameters.AddWithValue("@item"+i,ids[i]);
        await using var reader=await command.ExecuteReaderAsync(token);var result=new Dictionary<int,ItemInfo>();while(await reader.ReadAsync(token)){var item=ReadItem(reader,realm);result[item.ItemId]=item;}return result;
    }
    public async Task<ItemInfo?> GetItemAsync(string id,CancellationToken token=default)
    {
        var parts=id.Split('-');if(parts.Length!=2||Realm(parts[0]) is not {} realm||!int.TryParse(parts[1],NumberStyles.None,CultureInfo.InvariantCulture,out var itemId)||itemId<=0)return null;
        return(await Items(realm,[itemId],token)).GetValueOrDefault(itemId);
    }
    public async Task<ArmoryCharacter?> GetArmoryCharacterAsync(string realmId,string id,CancellationToken token=default)
    {
        if(Realm(realmId) is not {} realm||!uint.TryParse(id,NumberStyles.None,CultureInfo.InvariantCulture,out var guid))return null;
        var showBots=(await portalState.ReadConfiguration(token)).Settings.Policies?.ShowArmoryBots==true;
        var character=(await Characters(realm," AND c.guid=@guid"+(showBots?"":PublicCharacters(realm)),"c.guid",1,p=>p.AddWithValue("@guid",guid),token)).FirstOrDefault();if(character is null)return null;
        var equipped=new Dictionary<int,int>();
        await using(var connection=await Open(token))
        {
            await using var command=new MySqlCommand($"SELECT ci.slot,ii.itemEntry FROM {C(realm)}.character_inventory ci JOIN {C(realm)}.item_instance ii ON ii.guid=ci.item WHERE ci.guid=@guid AND ci.bag=0 AND ci.slot<19",connection);command.Parameters.AddWithValue("@guid",guid);
            await using var reader=await command.ExecuteReaderAsync(token);while(await reader.ReadAsync(token))equipped[reader.GetInt32("slot")]=reader.GetInt32("itemEntry");
        }
        var items=await Items(realm,equipped.Values,token);var equipment=SheetOrder.Select(slot=>new EquipmentSlotInfo(slot,SlotNames[slot],equipped.TryGetValue(slot,out var entry)&&items.TryGetValue(entry,out var item)?item:null)).ToArray();
        var stats=new List<CharacterStat>();
        await using(var connection=await Open(token))
        {
            await using var command=new MySqlCommand($"SELECT maxhealth,strength,agility,stamina,intellect,armor,attackPower,spellPower FROM {C(realm)}.character_stats WHERE guid=@guid",connection);command.Parameters.AddWithValue("@guid",guid);
            await using var reader=await command.ExecuteReaderAsync(token);
            if(await reader.ReadAsync(token)){foreach(var (field,label) in new[]{("maxhealth","Health"),("strength","Strength"),("agility","Agility"),("stamina","Stamina"),("intellect","Intellect"),("armor","Armor"),("attackPower","Attack Power"),("spellPower","Spell Power")})stats.Add(new(label,reader.GetUInt32(field).ToString(CultureInfo.InvariantCulture)));}
        }
        return new(character.Hero,character.Appearance,equipment,stats.ToArray(),await CharacterProfessions(realm,id,token),[],time.GetUtcNow(),false);
    }
}
