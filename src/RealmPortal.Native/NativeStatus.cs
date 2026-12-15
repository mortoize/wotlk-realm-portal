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
        await using var reader=await command.ExecuteReaderAsync(token);var realms=new List<RealmInfo>();var settings=(await portalState.ReadConfiguration(token)).Settings;
        while(await reader.ReadAsync(token)){var id=reader.GetInt32("id");var setting=settings.Realms.FirstOrDefault(r=>r.Id==id.ToString(CultureInfo.InvariantCulture));realms.Add(new(id.ToString(CultureInfo.InvariantCulture),string.IsNullOrWhiteSpace(setting?.Name)?reader.GetString("name"):setting.Name,(setting?.Enabled??options.Realms.First(r=>r.Id==id).Enabled)&&(reader.GetInt32("flag")&2)==0));}
        return realms.ToArray();
    }
    public async Task<PortalRuntime> GetRuntimeAsync(CancellationToken token=default)
    {var settings=(await portalState.ReadConfiguration(token)).Settings;return new("native",true,options.RegistrationEnabled&&settings.RegistrationEnabled,await RealmNames(token),dbc.HasAchievements,settings.PortalTitle,options.EnableAdminActions,settings.Theme,security is not null&&(await security.GetPolicyAsync(token)).EmailRequired,Welcome:settings.Welcome);}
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
        actor=await GetSessionAsync(actor,token);var portal=await portalState.Read(token);var runtime=await GetRuntimeAsync(token);var own=new List<CharacterInfo>();
        foreach(var realm in options.Realms)
        {
            var rows=await Characters(realm," AND c.account=@account","c.name,c.guid",1000,p=>p.AddWithValue("@account",actor.AccountId),token);
            foreach(var row in rows)own.Add(row.Private with{UnstuckAvailableAt=portal.Receipts.Values.Where(r=>r.ActorId==actor.AccountId&&r.RealmId==row.Private.RealmId&&r.CharacterId==row.Private.Id&&r.Action=="PlayerUnstuck"&&r.Status=="accepted").Select(r=>(DateTimeOffset?)r.At.AddMinutes((portal.Settings.Policies??new()).UnstuckCooldownMinutes)).Max(),Professions=await CharacterProfessions(realm,row.Private.Id,token)});
        }
        AdminSnapshot? admin=null;var realms=runtime.Realms;
        if(actor.IsAdmin)
        {
            var allowed=await AdminRealms(actor,token);realms=realms.Where(r=>allowed.Any(a=>a.Id.ToString(CultureInfo.InvariantCulture)==r.Id)).ToArray();var count=0;
            foreach(var realm in allowed){await using var connection=await Open(token);await using var command=new MySqlCommand($"SELECT COUNT(*) FROM {C(realm)}.characters WHERE deleteDate IS NULL AND name<>''",connection);count+=Convert.ToInt32(await command.ExecuteScalarAsync(token),CultureInfo.InvariantCulture);}
            var state=portal;var global=await GlobalAdmin(actor,token);
            var settings=state.Settings with{Providers=state.Settings.Providers.Select(p=>p with{ClientId=global?p.ClientId:"",HasCredentials=global&&state.Secrets.ContainsKey("provider:"+p.Id),WebhookId=global?p.WebhookId:"",HasWebhookSecret=global&&state.Secrets.ContainsKey("webhook:"+p.Id)}).ToArray(),Realms=state.Settings.Realms.Where(r=>allowed.Any(a=>a.Id.ToString(CultureInfo.InvariantCulture)==r.Id)).Select(r=>r with{Name=runtime.Realms.FirstOrDefault(a=>a.Id==r.Id)?.Name??r.Name,HasCredentials=state.Secrets.ContainsKey(r.Id)||options.Realms.First(a=>a.Id.ToString(CultureInfo.InvariantCulture)==r.Id).SoapPassword.Length>0}).ToArray()};
            var audit=state.Audit.Where(a=>a.RealmId=="global"?global:allowed.Any(r=>r.Id.ToString(CultureInfo.InvariantCulture)==a.RealmId)).TakeLast(100).Reverse().Select(a=>a.Line).ToArray();
            var operations=state.Receipts.Where(p=>p.Value.RealmId!="global"&&allowed.Any(r=>r.Id.ToString(CultureInfo.InvariantCulture)==p.Value.RealmId)).OrderByDescending(p=>p.Value.At).Take(100).Select(p=>new AdminOperationInfo(p.Key,p.Value.RealmId,p.Value.CharacterId,p.Value.Action,p.Value.Reason,p.Value.Status,p.Value.Message,p.Value.At,p.Value.NativeJobId)).ToArray();
            admin=new(settings,[],playerServices is null?[]:await playerServices.ListAsync(actor,realms.Select(r=>r.Id).ToArray(),token),audit,count,global,operations);
        }
        var paymentWallet=paymentService is not null?await paymentService.WalletAsync(actor,token):((WalletInfo Wallet,LedgerLine[] Ledger,RealmPortal.Native.Persistence.PortalPaymentRow[] Orders))(new("0","0","0"),[],[]);
        return new(actor with{SessionToken=null},realms,own.ToArray(),[],[],paymentWallet.Wallet,new("unavailable",false,false,false,DateTimeOffset.MinValue,(portal.Settings.Policies??new()).DailyRewardAmount),playerServices is null?[]:await playerServices.ListAsync(actor,null,token),paymentWallet.Ledger,"azerothcore-native-v1",admin,(await portalState.ReadConfiguration(token)).Settings.Theme,runtime,PlayerCatalog(portal.Settings));
    }
}
