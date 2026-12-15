using System.Globalization;
using MySqlConnector;
using RealmPortal.Contracts;
namespace RealmPortal.Native;

public sealed partial class NativeBackend
{
    private static readonly Dictionary<int,string> Classes=new(){{1,"warrior"},{2,"paladin"},{3,"hunter"},{4,"rogue"},{5,"priest"},{6,"death-knight"},{7,"shaman"},{8,"mage"},{9,"warlock"},{11,"druid"}};
    private static readonly Dictionary<int,string> Races=new(){{1,"Human"},{2,"Orc"},{3,"Dwarf"},{4,"Night Elf"},{5,"Undead"},{6,"Tauren"},{7,"Gnome"},{8,"Troll"},{10,"Blood Elf"},{11,"Draenei"}};
    private static readonly Dictionary<int,string> Professions=new(){{164,"blacksmith"},{165,"leatherworking"},{171,"alchemy"},{182,"herbalism"},{186,"mining"},{197,"tailoring"},{202,"engineering"},{333,"enchanting"},{393,"skinning"},{755,"jewelcrafting"},{773,"inscription"},{185,"cooking"},{356,"fishing"},{129,"firstaid"}};
    private static string Faction(int race)=>race is 1 or 3 or 4 or 7 or 11?"Alliance":"Horde";
    private NativeRealm? Realm(string id)=>options.Realms.FirstOrDefault(r=>r.Id.ToString(CultureInfo.InvariantCulture)==id);
    private static string C(NativeRealm realm)=>NativeOptions.Identifier(realm.CharacterDatabase);
    private static string W(NativeRealm realm)=>NativeOptions.Identifier(realm.WorldDatabase);
    private string IsBot(NativeRealm realm)
    {
        var clauses=new List<string>();
        if(!string.IsNullOrEmpty(realm.PlayerbotsDatabase))clauses.Add($"EXISTS(SELECT 1 FROM {NativeOptions.Identifier(realm.PlayerbotsDatabase)}.playerbots_account_type pb WHERE pb.account_id=c.account AND pb.account_type IN (1,2))");
        if(options.ExcludedArmoryAccounts.Length>0)clauses.Add("c.account IN ("+string.Join(',',options.ExcludedArmoryAccounts)+")");
        return clauses.Count==0?"FALSE":"("+string.Join(" OR ",clauses)+")";
    }
    private string PublicCharacters(NativeRealm realm)=>" AND NOT "+IsBot(realm);
    private sealed record StoredCharacter(CharacterInfo Private, ArmoryHero Hero, CharacterAppearance Appearance, string Health,int SpecCount,int ActiveSpec);

    private string Projection(NativeRealm realm)
    {
        var c=C(realm);var w=W(realm);
        var points=dbc.HasAchievements?$"COALESCE((SELECT SUM(COALESCE(ad.Points,CASE ca.achievement WHEN 0 THEN 0 {dbc.PointsCase} ELSE 0 END)) FROM {c}.character_achievement ca LEFT JOIN {w}.achievement_dbc ad ON ad.ID=ca.achievement WHERE ca.guid=c.guid),0)":"NULL";
        return $"SELECT c.guid,c.account,c.name,c.race,c.`class`,c.gender,c.level,c.health,c.playerFlags,c.skin,c.face,c.hairStyle,c.hairColor,c.facialStyle,c.money,c.online,c.talentGroupsCount,c.activeTalentGroup,c.map,c.zone,c.at_login,{IsBot(realm)} isBot,COALESCE(g.name,'') guild, {points} points,c.totalKills,COALESCE((SELECT FLOOR(AVG(it.ItemLevel)) FROM {c}.character_inventory ci JOIN {c}.item_instance ii ON ii.guid=ci.item JOIN {w}.item_template it ON it.entry=ii.itemEntry WHERE ci.guid=c.guid AND ci.bag=0 AND ci.slot<19 AND ci.slot NOT IN (3,18)),0) ilvl,h.mapId homeMap,h.zoneId homeZone FROM {c}.characters c LEFT JOIN {c}.guild_member gm ON gm.guid=c.guid LEFT JOIN {c}.guild g ON g.guildid=gm.guildid LEFT JOIN {c}.character_homebind h ON h.guid=c.guid AND h.mapId IN (0,1,530,571) WHERE c.deleteDate IS NULL AND c.name<>''";
    }
    private static StoredCharacter ReadCharacter(MySqlDataReader row,NativeRealm realm)
    {
        var id=row.GetUInt32("guid").ToString(CultureInfo.InvariantCulture);var race=row.GetInt32("race");var classId=row.GetInt32("class");var classKey=Classes.GetValueOrDefault(classId,"warrior");var realmId=realm.Id.ToString(CultureInfo.InvariantCulture);
        var home=row.IsDBNull(row.GetOrdinal("homeMap"))?null:$"Map {row.GetUInt32("homeMap")} · Zone {row.GetUInt32("homeZone")}";
        var faction=Faction(race);
        var character=new CharacterInfo(id,row.GetUInt32("account").ToString(CultureInfo.InvariantCulture),realmId,row.GetString("name"),classKey,row.GetInt32("level"),"—",row.GetBoolean("online"),home,race switch{3 or 7=>"Ironforge",4=>"Darnassus",2 or 8=>"Orgrimmar",5=>"Undercity",6=>"Thunder Bluff",10=>"Silvermoon",11=>"Exodar",_=>"Stormwind"},$"Map {row.GetInt32("map")} · Zone {row.GetInt32("zone")}",row.GetUInt32("money").ToString(CultureInfo.InvariantCulture),[],Revision:CharacterRevision(row),IsBot:row.GetBoolean("isBot"),IsDead:row.GetUInt32("health")==0||(row.GetUInt32("playerFlags")&16)!=0,ResurrectionPending:(row.GetUInt32("at_login")&0x800)!=0,PendingServiceFlags:(int)(row.GetUInt32("at_login")&201));
        return new(character,new(id,character.Name,realmId,classKey,Races.GetValueOrDefault(race,"Unknown"),faction,character.Level,"—",row.GetString("guild"),row.GetInt32("ilvl"),row.IsDBNull(row.GetOrdinal("points"))?null:row.GetInt32("points"),row.GetInt32("totalKills"),character.Online,character.IsBot),new(race,row.GetInt32("gender"),classId,row.GetInt32("skin"),row.GetInt32("face"),row.GetInt32("hairStyle"),row.GetInt32("hairColor"),row.GetInt32("facialStyle")),row.GetUInt32("health").ToString(CultureInfo.InvariantCulture),row.GetInt32("talentGroupsCount"),row.GetInt32("activeTalentGroup"));
    }
    private static int CharacterRevision(MySqlDataReader row)
    {
        var material=$"{row["guid"]}|{row["account"]}|{row["name"]}|{row["level"]}|{row["race"]}|{row["online"]}|{row["at_login"]}|{row["health"]}|{row["playerFlags"]}|{row["activeTalentGroup"]}|{row["talentGroupsCount"]}";
        return System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(material)))&int.MaxValue;
    }
    private async Task<List<StoredCharacter>> Characters(NativeRealm realm,string where,string order,int limit,Action<MySqlParameterCollection>? bind,CancellationToken token)
    {
        await using var connection=await Open(token);await using var command=new MySqlCommand(Projection(realm)+where+" ORDER BY "+order+" LIMIT "+limit.ToString(CultureInfo.InvariantCulture),connection);
        bind?.Invoke(command.Parameters);var result=new List<StoredCharacter>();await using(var reader=await command.ExecuteReaderAsync(token)){while(await reader.ReadAsync(token))result.Add(ReadCharacter(reader,realm));}
        if(result.Count>0&&dbc.Armory.TalentRanks.Count>0)
        {
            await using var talents=new MySqlCommand($"SELECT guid,spell,specMask FROM {C(realm)}.character_talent WHERE guid IN ("+string.Join(',',result.Select((_,i)=>"@g"+i))+")",connection);
            for(var i=0;i<result.Count;i++)talents.Parameters.AddWithValue("@g"+i,result[i].Private.Id);
            var points=new Dictionary<string,Dictionary<uint,int>>();await using(var reader=await talents.ExecuteReaderAsync(token)){while(await reader.ReadAsync(token)){var id=reader.GetUInt32("guid").ToString(CultureInfo.InvariantCulture);if(!points.TryGetValue(id,out var values))points[id]=values=[];values[reader.GetUInt32("spell")]=reader.GetInt32("specMask");}}
            for(var i=0;i<result.Count;i++){var r=result[i];var spec=dbc.Armory.Specialization(r.Appearance.ClassId,r.ActiveSpec,points.GetValueOrDefault(r.Private.Id)??[]);result[i]=r with{Private=r.Private with{Spec=spec},Hero=r.Hero with{Spec=spec}};}
        }
        return result;
    }
    private async Task<ProfessionInfo[]> CharacterProfessions(NativeRealm realm,string guid,CancellationToken token)
    {
        await using var connection=await Open(token);var learned=new HashSet<uint>();await using(var spells=new MySqlCommand($"SELECT spell FROM {C(realm)}.character_spell WHERE guid=@guid",connection)){spells.Parameters.AddWithValue("@guid",guid);await using var reader=await spells.ExecuteReaderAsync(token);while(await reader.ReadAsync(token))learned.Add(reader.GetUInt32(0));}
        await using var command=new MySqlCommand($"SELECT skill,value,`max` FROM {C(realm)}.character_skills WHERE guid=@guid",connection);command.Parameters.AddWithValue("@guid",guid);
        await using var skills=await command.ExecuteReaderAsync(token);var result=new List<ProfessionInfo>();
        while(await skills.ReadAsync(token))if(Professions.TryGetValue(skills.GetInt32("skill"),out var key)){var recipes=(dbc.Armory.Recipes.GetValueOrDefault(skills.GetInt32("skill"))??[]).Where(learned.Contains).Select(id=>dbc.Armory.Spells[id]).OrderBy(s=>s.Name,StringComparer.Ordinal).Select(s=>new ProfessionRecipe((int)s.Id,s.Name,s.Icon)).ToArray();result.Add(new(key,CatalogRules.Professions.GetValueOrDefault(key,key),skills.GetInt32("value"),recipes.Length,CatalogRules.Secondary(key),skills.GetInt32("max"),recipes));}
        return result.ToArray();
    }
    private async Task<NativeRealm[]> AdminRealms(PortalActor actor,CancellationToken token)
    {
        if(!actor.IsAdmin)throw new DemoException("Adminjog szükséges.",403);
        await using var connection=await Open(token);await using var command=new MySqlCommand($"SELECT RealmID FROM {auth}.account_access WHERE id=@id AND gmlevel>=@level",connection);command.Parameters.AddWithValue("@id",actor.AccountId);command.Parameters.AddWithValue("@level",options.MinimumGmLevel);
        await using var reader=await command.ExecuteReaderAsync(token);var ids=new List<int>();while(await reader.ReadAsync(token))ids.Add(reader.GetInt32(0));return options.Realms.Where(r=>ids.Contains(-1)||ids.Contains(r.Id)).ToArray();
    }
    public async Task<CharacterInfo[]> SearchCharactersAsync(PortalActor actor,string query,string realmId,CancellationToken token=default)
    {
        actor=await GetSessionAsync(actor,token);var allowed=await AdminRealms(actor,token);
        if(query.Trim().Length<2&&!uint.TryParse(query.Trim(),out _))return [];if(query.Length>80)throw new DemoException("Érvénytelen karakterkeresés.");
        if(realmId!="all"&&!allowed.Any(r=>r.Id.ToString(CultureInfo.InvariantCulture)==realmId))throw new DemoException("Ehhez a realmhez nincs adminjog.",403);
        var result=new List<CharacterInfo>();foreach(var realm in allowed.Where(r=>realmId=="all"||r.Id.ToString(CultureInfo.InvariantCulture)==realmId))
        {var rows=await Characters(realm,$" AND (LOWER(c.name) LIKE LOWER(@search) OR CAST(c.guid AS CHAR)=@exact OR c.account IN (SELECT id FROM {auth}.account WHERE LOWER(username) LIKE LOWER(@search) OR CAST(id AS CHAR)=@exact))","(CAST(c.guid AS CHAR)=@exact) DESC,c.name,c.guid",12,p=>{p.AddWithValue("@search","%"+query.Trim()+"%");p.AddWithValue("@exact",query.Trim());},token);result.AddRange(rows.Select(c=>c.Private));}
        return result.OrderByDescending(c=>c.Id==query.Trim()).ThenBy(c=>c.Name,StringComparer.OrdinalIgnoreCase).ThenBy(c=>c.Id,StringComparer.Ordinal).Take(12).ToArray();
    }
    private static void ValidateArmory(ArmoryQuery q)
    {
        if(q.Search is null || q.Search.Length>80 || q.Page<1 || q.PageSize is not (10 or 25 or 50) || q.MinLevel<1 || q.MaxLevel>80 || q.MinLevel>q.MaxLevel || q.Sort is not ("name" or "level" or "ilvl" or "achievements" or "honor" or "realm" or "class" or "faction" or "online") || q.Class!="all"&&!CatalogRules.Classes.ContainsKey(q.Class) || q.Faction is not ("all" or "Alliance" or "Horde") || q.Online is not("all" or "online" or "offline"))throw new DemoException("Érvénytelen Armory-szűrés.");
    }
    public async Task<ArmoryPage> GetArmoryAsync(ArmoryQuery query,CancellationToken token=default)
    {
        var showBots=(await portalState.ReadConfiguration(token)).Settings.Policies?.ShowArmoryBots==true;
        ValidateArmory(query);if(query.Sort=="achievements"&&!dbc.HasAchievements)throw new DemoException("Az achievementpont-adat jelenleg nem érhető el.",501);
        var realms=options.Realms.Where(r=>query.Realm=="all"||r.Id.ToString(CultureInfo.InvariantCulture)==query.Realm).ToArray();
        var where=" AND c.level BETWEEN @min AND @max";if(query.Online!="all")where+=" AND c.online="+(query.Online=="online"?"1":"0");
        if(query.Class!="all")where+=" AND c.`class`=@class";
        if(query.Faction!="all")where+=query.Faction=="Alliance"?" AND c.race IN (1,3,4,7,11)":" AND c.race IN (2,5,6,8,10)";
        var matchedClasses=Classes.Where(p=>CatalogRules.Classes[p.Value].Contains(query.Search.Trim(),StringComparison.OrdinalIgnoreCase)).Select(p=>p.Key).ToArray();
        var matchedRaces=Races.Where(p=>p.Value.Contains(query.Search.Trim(),StringComparison.OrdinalIgnoreCase)).Select(p=>p.Key).ToArray();
        if(!string.IsNullOrWhiteSpace(query.Search))where+=" AND (LOWER(c.name) LIKE LOWER(@search) OR LOWER(g.name) LIKE LOWER(@search)"+(matchedClasses.Length>0?" OR c.`class` IN ("+string.Join(',',matchedClasses)+")":"")+(matchedRaces.Length>0?" OR c.race IN ("+string.Join(',',matchedRaces)+")":"")+")";
        void Bind(MySqlParameterCollection p){p.AddWithValue("@min",query.MinLevel);p.AddWithValue("@max",query.MaxLevel);p.AddWithValue("@search","%"+query.Search.Trim()+"%");p.AddWithValue("@class",Classes.FirstOrDefault(k=>k.Value==query.Class).Key);}
        var total=0;
        foreach(var realm in realms)
        {
            await using var connection=await Open(token);await using var count=new MySqlCommand($"SELECT COUNT(*) FROM {C(realm)}.characters c LEFT JOIN {C(realm)}.guild_member gm ON gm.guid=c.guid LEFT JOIN {C(realm)}.guild g ON g.guildid=gm.guildid WHERE c.deleteDate IS NULL AND c.name<>''"+where+(showBots?"":PublicCharacters(realm)),connection);Bind(count.Parameters);total+=Convert.ToInt32(await count.ExecuteScalarAsync(token),CultureInfo.InvariantCulture);
        }
        var pages=Math.Max(1,(total+query.PageSize-1)/query.PageSize);var page=Math.Min(query.Page,pages);var rows=new List<ArmoryHero>();var sort=query.Sort switch{"name"=>"c.name","level"=>"c.level","ilvl"=>"ilvl","achievements"=>"points","online"=>"c.online","faction"=>"CASE WHEN c.race IN(1,3,4,7,11) THEN 0 ELSE 1 END","class"=>"CASE c.`class` "+string.Join(" ",Classes.Select(c=>"WHEN "+c.Key+" THEN '"+CatalogRules.Classes[c.Value]+"'"))+" END","realm"=>"c.name",_=>"c.totalKills"};
        foreach(var realm in realms)rows.AddRange((await Characters(realm,where+(showBots?"":PublicCharacters(realm)),sort+(query.Descending&&query.Sort!="realm"?" DESC":" ASC")+",c.name,c.guid",page*query.PageSize,Bind,token)).Select(r=>r.Hero));
        var realmLabels=query.Sort=="realm"?(await RealmNames(token)).ToDictionary(r=>r.Id,r=>r.Name):new Dictionary<string,string>();
        Func<ArmoryHero,object> key=query.Sort switch{"level"=>h=>h.Level,"ilvl"=>h=>h.AverageItemLevel,"achievements"=>h=>h.AchievementPoints??0,"honor"=>h=>h.HonorableKills,"realm"=>h=>realmLabels.GetValueOrDefault(h.RealmId,h.RealmId),"class"=>h=>CatalogRules.Classes[h.ClassKey],"faction"=>h=>h.Faction,"online"=>h=>h.Online,_=>h=>h.Name};
        var ordered=query.Descending?rows.OrderByDescending(key):rows.OrderBy(key);
        return new(ordered.ThenBy(h=>h.Name,StringComparer.OrdinalIgnoreCase).ThenBy(h=>h.RealmId,StringComparer.Ordinal).ThenBy(h=>uint.Parse(h.Id,CultureInfo.InvariantCulture)).Skip((page-1)*query.PageSize).Take(query.PageSize).ToArray(),total,page,query.PageSize,pages);
    }
}
