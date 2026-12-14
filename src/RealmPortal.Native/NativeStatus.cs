using System.Globalization;
using System.Net.Sockets;
using MySqlConnector;
using RealmPortal.Contracts;
namespace RealmPortal.Native;

public sealed partial class NativeBackend
{
    private async Task<RealmInfo[]> RealmNames(CancellationToken token)
    {
        await using var connection=await Open(token);await using var command=new MySqlCommand($"SELECT id,name,flag FROM {auth}.realmlist WHERE id IN ("+string.Join(',',options.Realms.Select(r=>r.Id))+") ORDER BY id",connection);
        await using var reader=await command.ExecuteReaderAsync(token);var realms=new List<RealmInfo>();
        while(await reader.ReadAsync(token)){var id=reader.GetInt32("id");realms.Add(new(id.ToString(CultureInfo.InvariantCulture),reader.GetString("name"),options.Realms.First(r=>r.Id==id).Enabled&&(reader.GetInt32("flag")&2)==0));}
        return realms.ToArray();
    }
    public async Task<PortalRuntime> GetRuntimeAsync(CancellationToken token=default)=>new("native",true,options.RegistrationEnabled,await RealmNames(token),dbc.HasAchievements);
    public async Task<PortalStatus> GetStatusAsync(CancellationToken token=default)
    {
        var realms=await RealmNames(token);
        var results=await Task.WhenAll(realms.Select(async realm=>
        {
            if(!realm.Online)return realm;
            var target=Realm(realm.Id)!;using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(TimeSpan.FromSeconds(2));
            try{using var client=new TcpClient();await client.ConnectAsync(target.Host,target.Port,timeout.Token);return realm;}
            catch(Exception e)when(e is SocketException or OperationCanceledException){token.ThrowIfCancellationRequested();return realm with{Online=false};}
        }));
        return new("RealmPortal.Functions","native",true,results,time.GetUtcNow());
    }
    public async Task<PortalSnapshot> GetSnapshotAsync(PortalActor actor,CancellationToken token=default)
    {
        actor=await GetSessionAsync(actor,token);var runtime=await GetRuntimeAsync(token);var own=new List<CharacterInfo>();
        foreach(var realm in options.Realms)
        {
            var rows=await Characters(realm," AND c.account=@account","c.name,c.guid",1000,p=>p.AddWithValue("@account",actor.AccountId),token);
            foreach(var row in rows)own.Add(row.Private with{Professions=await CharacterProfessions(realm,row.Private.Id,token)});
        }
        AdminSnapshot? admin=null;var realms=runtime.Realms;
        if(actor.IsAdmin)
        {
            var allowed=await AdminRealms(actor,token);realms=realms.Where(r=>allowed.Any(a=>a.Id.ToString(CultureInfo.InvariantCulture)==r.Id)).ToArray();var count=0;
            foreach(var realm in allowed){await using var connection=await Open(token);await using var command=new MySqlCommand($"SELECT COUNT(*) FROM {C(realm)}.characters WHERE deleteDate IS NULL AND name<>''",connection);count+=Convert.ToInt32(await command.ExecuteScalarAsync(token),CultureInfo.InvariantCulture);}
            admin=new(new(realms.Select(r=>new RealmSettings(r.Id,r.Name,"",7878,r.Online)).ToArray(),new(),new(),[],false,"day","0",24,"dalaran",""),[],[],[],count);
        }
        return new(actor with{SessionToken=null},realms,own.ToArray(),[],[],new("0","0","0"),new("unavailable",false,false,false,DateTimeOffset.MinValue),[],[],"azerothcore-native-v1",admin,"dalaran",runtime);
    }
    private static DemoException NotConnected()=>new("Ez a művelet még nincs natívan bekötve. Játékadat nem változott.",501);
    public Task<QuoteInfo> CreateQuoteAsync(PortalActor actor,QuoteRequest request,CancellationToken token=default)=>throw NotConnected();
    public Task<CommandResult> ExecuteAsync(PortalActor actor,CommandRequest request,CancellationToken token=default)=>throw NotConnected();
    public Task<RealmProbeResult> ProbeRealmsAsync(PortalActor actor,RealmProbeRequest request,CancellationToken token=default)=>throw NotConnected();
}
