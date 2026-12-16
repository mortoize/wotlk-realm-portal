using System.Globalization;
using System.Text.Json;
using MySqlConnector;
using RealmPortal.Contracts;
using RealmPortal.Native.Persistence;

namespace RealmPortal.Native;

public sealed partial class NativeBackend
{
    private readonly PlayerServices? playerServices;
    private readonly MySqlServiceOrders? serviceOrders;
    private PlayerServiceInfo[] PlayerCatalog(AdminSettings settings)=>ServicePricing.ServiceKeys.Where(k=>k is not ("merge" or "transfer")).Select(k=>
        new PlayerServiceInfo(k,playerServices is not null&&options.EnableAdminActions&&PlayerServices.Supported.Contains(k)&&settings.Services.GetValueOrDefault(k),
            playerServices is null?"Ez a szolgáltatás jelenleg nem érhető el.":!PlayerServices.Supported.Contains(k)?"Ez a szolgáltatás ezen a szerveren még nem rendelhető.":!options.EnableAdminActions?"A szolgáltatások jelenleg szünetelnek.":!settings.Services.GetValueOrDefault(k)?"Az admin jelenleg nem engedélyezte ezt a szolgáltatást.":"")).ToArray();
    private async Task<CharacterInfo> OwnedServiceCharacter(PortalActor actor,NativeRealm realm,string? id,CancellationToken token)
    {
        if(!uint.TryParse(id,NumberStyles.None,CultureInfo.InvariantCulture,out var guid)||guid==0)throw new DemoException("Válassz pontos karaktert.");
        return(await Characters(realm," AND c.guid=@guid AND c.account=@owner","c.guid",1,p=>{p.AddWithValue("@guid",guid);p.AddWithValue("@owner",actor.AccountId);},token)).FirstOrDefault()?.Private??throw new DemoException("A karakter nem található.",404);
    }
    private sealed class PlayerGateway(NativeBackend owner):IPlayerServiceGateway
    {
        private static string Text(JsonElement json,string key)=>json.TryGetProperty(key,out var value)?value.ToString():"";
        private static bool Yes(JsonElement json,string key)=>json.TryGetProperty(key,out var value)&&value.ValueKind==JsonValueKind.True;
        private static int Flag(string kind)=>kind switch{"rename"=>1,"customize"=>8,"race"=>128,"faction"=>64,_=>0};
        private static string Prefix(string kind)=>kind=="dm"?"dm":"playerbots";
        private async Task<(NativeRealm Realm,AdminSettings Settings)> Available(string id,string kind,CancellationToken token)
        {
            if(!PlayerServices.Supported.Contains(kind))throw new DemoException("Ez a szolgáltatás ezen a szerveren még nem rendelhető.",501);
            var settings=(await owner.portalState.ReadConfiguration(token)).Settings;
            var realm=owner.options.Realms.FirstOrDefault(x=>x.Id.ToString(CultureInfo.InvariantCulture)==id&&x.Enabled)??throw new DemoException("A realm nem elérhető.",404);
            if(!owner.options.EnableAdminActions||!settings.Services.GetValueOrDefault(kind)||settings.Realms.FirstOrDefault(x=>x.Id==id)?.Enabled!=true)throw new DemoException("Ez a szolgáltatás jelenleg nem érhető el.",409);
            if(kind is "profession" or "recipes"&&settings.Professions?.Configured!=true)throw new DemoException("A profession szolgáltatást az admin még nem állította be.",409);
            return(realm,settings);
        }
        public async Task<ServicePreview> PreviewAsync(PortalActor actor,QuoteRequest request,CancellationToken token)
        {
            if(request.Kind=="store-set")return await owner.PreviewStoreSet(actor,request,token);
            if(request.Kind=="store")return await owner.PreviewStore(actor,request,token);
            if(request.Kind is "profession" or "recipes")
            {
                var (native,professionSettings)=await Available(request.RealmId,request.Kind,token);
                var professionCharacter=await owner.OwnedServiceCharacter(actor,native,request.CharacterId,token);
                PlayerServicePolicy.ValidateCharacter(actor,request,professionCharacter);
                return await owner.PreviewProfession(actor,request,native,professionSettings,professionCharacter,false,token);
            }
            if(request.AdminAction is not null||request.ProductId is not null||request.Profession is not null||request.Kind!="ff"&&request.FastForward is not null)throw new DemoException("Érvénytelen szolgáltatáskérés.");
            var(realm,settings)=await Available(request.RealmId,request.Kind,token);var details=new List<string>();
            var context="";CharacterInfo? character=null;var target=actor.Name;var targetKey="account:"+request.RealmId+":"+actor.AccountId+":"+request.Kind;
            var price=ServicePricing.Complete(settings.Prices).GetValueOrDefault(request.Kind,"0");
            if(request.Kind=="ff"&&request.FastForward is {Mode:"prepare"} preparation)
            {
                if(request.CharacterId is not null)throw new DemoException("Prepare esetén ne válassz meglévő karaktert.");
                NativeAdminCommands.FastForward(actor.Name,preparation,false,"validation-key");
                // Native reserve freezes the profile for the next new character of this class.
                context=JsonSerializer.Serialize(preparation);targetKey+=":"+preparation.ClassKey;
                details.Add("A következő megfelelő új karakter első belépésekor kerül feldolgozásra.");
            }
            else if(request.Kind is "dm" or "pb")
            {
                if(request.CharacterId is not null)throw new DemoException("A hozzáférés az egész WotLK accounthoz tartozik.");
                using var reply=FastForwardReply(await owner.Soap(realm,Prefix(request.Kind)+" access status "+WotlkCredentials.AccountName(actor.Name)+" --format json",token));
                var root=reply.RootElement;var data=root.GetProperty("data");
                if(Text(root,"realmId")!=request.RealmId||Text(data,"accountId")!=actor.AccountId)throw new InvalidDataException("Access status target mismatch.");
                if(Text(data,"moduleState")!="enabled")throw new DemoException("A modul ezen a realmen jelenleg nem érhető el.",409);
                if(Yes(data,"ownAccess")||Yes(data,"gmBypass")||Yes(data,"localGrant"))throw new DemoException("Ehhez a modulhoz már van hozzáférésed.",409);
                if(Yes(data,"localDeny")||Text(data,"pendingOperationId").Length>0)throw new DemoException("A hozzáférés adminellenőrzést igényel.",409);
                context=actor.AccountId;details.Add("A hozzáférés a kiválasztott realmen a teljes WotLK accountra érvényes.");
            }
            else
            {
                character=await owner.OwnedServiceCharacter(actor,realm,request.CharacterId,token);
                PlayerServicePolicy.ValidateCharacter(actor,request,character);
                target=character.Name;targetKey="character:"+request.RealmId+":"+character.Id;
                if(request.Kind=="ff")
                {
                    var f=request.FastForward??throw new DemoException("FastForward-profil szükséges.");
                    if(f.Mode!="apply"||f.ClassKey!=character.ClassKey||f.Level<character.Level)throw new DemoException("A FastForward-profil nem alkalmazható erre a karakterre.");
                    using var preview=FastForwardReply(await owner.Soap(realm,NativeAdminCommands.FastForward(character.Name,f,true,"preview-validation"),token));
                    var data=preview.RootElement;
                    if(Text(data,"characterGuid")!=character.Id||Text(data,"status")!="preview"||Text(data,"planHash") is "" or "0")throw new InvalidDataException("Invalid FastForward preview.");
                    context=Text(data,"planHash");details.Add($"{f.Level} · {f.Gear} · {f.Spec}");
                    details.Add("A feldolgozást a játékba belépés indítja el. A SHARD a teljesítésig foglalásban marad.");
                }
                else details.Add("A következő belépéskor a karakterválasztón fejezheted be a módosítást.");
            }
            if(request.Kind=="ff")price=ServicePricing.FastForward(settings.Prices,request.FastForward!.Level,request.FastForward.Gear);
            details.Add("A SHARD csak igazolt teljesítéskor kerül levonásra; bizonytalan eredménynél foglalásban marad.");
            var quote=new QuoteInfo("",request.Kind,PlayerServices.Name(request.Kind),request.RealmId,character?.Id,target,character?.Revision??1,price,DateTimeOffset.MinValue,details.ToArray(),request);
            return new(quote,context,settings.Revision,targetKey);
        }
        public async Task<ServiceOutcome> DispatchAsync(PortalActor actor,PortalServiceOrderRow order,QuoteInfo quote,string context,CancellationToken token)
        {
            if(order.Kind=="store-set")return await owner.DispatchStoreSet(actor,order,quote,context,token);
            if(order.Kind=="store")return await owner.DispatchStore(actor,order,quote,context,token);
            NativeRealm realm;
            try
            {
                (realm,_)=await Available(order.RealmId,order.Kind,token);
                if(order.CharacterId is not null)
                {
                    var c=await owner.OwnedServiceCharacter(actor,realm,order.CharacterId,token);
                    if(c.Revision!=quote.Revision||c.Online&&order.Kind is not ("profession" or "recipes")||c.IsBot||c.PendingServiceFlags!=0)return new("failed","A karakter állapota megváltozott; nem indult művelet. A SHARD-foglalás felszabadult.");
                }
            }
            catch(DemoException e){return new("failed",e.Message+" A SHARD-foglalás felszabadult.");}
            if(order.Kind is "profession" or "recipes")return await owner.DispatchProfession(realm,order,context,token);
            if(Flag(order.Kind)!=0)
            {
                await owner.Soap(realm,NativeAdminCommands.Action(order.Kind,quote.Target),token);
                return await InspectFlag(actor,realm,order,token);
            }
            if(order.Kind=="ff")
            {
                var response=await owner.Soap(realm,NativeAdminCommands.FastForward(quote.Target,quote.Request.FastForward!,false,order.NativeRequestId),token);
                using var json=FastForwardReply(response,true);return PlayerServiceReplies.FastForward(json.RootElement,order,quote,context);
            }
            var result=await owner.Soap(realm,Prefix(order.Kind)+" access grant "+WotlkCredentials.AccountName(actor.Name)+" --request-id "+NativeAdminCommands.RequestKey(order.NativeRequestId)+" --format json",token);
            using var access=FastForwardReply(result,true);return PlayerServiceReplies.Access(access.RootElement,order);
        }
        private async Task<ServiceOutcome> InspectFlag(PortalActor actor,NativeRealm realm,PortalServiceOrderRow order,CancellationToken token)
        {
            var character=await owner.OwnedServiceCharacter(actor,realm,order.CharacterId,token);
            return (character.PendingServiceFlags&Flag(order.Kind))!=0?new("completed","A karakterváltoztatás engedélyezve. A játékban a következő belépéskor fejezheted be."):new("unknown","A karakterváltoztatás eredménye ellenőrzést igényel. A SHARD-foglalás megmaradt.");
        }
        public async Task<ServiceOutcome> InspectAsync(PortalActor actor,PortalServiceOrderRow order,QuoteInfo quote,string context,bool cancel,CancellationToken token)
        {
            if(order.Kind=="store-set")return await owner.InspectStoreSet(actor,order,context,cancel,token);
            if(order.Kind=="store")return await owner.InspectStore(actor,order,context,cancel,token);
            // Inspection remains possible after the service or realm is disabled in the shop.
            var realm=owner.Realm(order.RealmId)??throw new DemoException("A realm nem található.",404);
            if(order.Kind is "profession" or "recipes")return await owner.InspectProfession(realm,order,context,cancel,token);
            if(Flag(order.Kind)!=0)return cancel?new("unknown","Ez a karakterváltoztatás már nem vonható vissza automatikusan."):await InspectFlag(actor,realm,order,token);
            if(order.Kind=="ff")
            {
                var verb=cancel?"cancel":"status";
                using var reply=FastForwardReply(await owner.Soap(realm,"ff "+verb+" "+NativeAdminCommands.FastForwardReference(order.NativeRequestId)+" --format json",token),true);
                return PlayerServiceReplies.FastForward(reply.RootElement,order,quote,context);
            }
            if(cancel||string.IsNullOrEmpty(order.NativeOperationId))return new("unknown","A hozzáférés eredményét adminnak kell egyeztetnie. A SHARD-foglalás megmaradt.");
            using var json=FastForwardReply(await owner.Soap(realm,Prefix(order.Kind)+" access operation "+NativeAdminCommands.RequestKey(order.NativeOperationId)+" --format json",token),true);
            return PlayerServiceReplies.Access(json.RootElement,order);
        }
        public async Task<ServiceOutcome?> ReconcileAsync(PortalServiceOrderRow order,QuoteInfo quote,string context,CancellationToken token)
        {
            var realm=owner.Realm(order.RealmId)??throw new InvalidDataException("Stored realm missing.");
            if(order.Kind is "profession" or "recipes")return await owner.InspectProfession(realm,order,context,false,token);
            if(order.Kind=="ff")
            {
                using var reply=FastForwardReply(await owner.Soap(realm,"ff status "+NativeAdminCommands.FastForwardReference(order.NativeRequestId)+" --format json",token),true);
                return PlayerServiceReplies.FastForward(reply.RootElement,order,quote,context);
            }
            if(order.Kind is "dm" or "pb"&&order.NativeOperationId is {Length:>0})
            {
                using var reply=FastForwardReply(await owner.Soap(realm,Prefix(order.Kind)+" access operation "+NativeAdminCommands.RequestKey(order.NativeOperationId)+" --format json",token),true);
                return PlayerServiceReplies.Access(reply.RootElement,order);
            }
            return null;
        }
    }
}

public static class PlayerServicePolicy
{
    public static void ValidateCharacter(PortalActor actor,QuoteRequest request,CharacterInfo character)
    {
        if(character.AccountId!=actor.AccountId||character.Id!=request.CharacterId||character.RealmId!=request.RealmId)throw new DemoException("A karakter nem található.",404);
        if(character.IsBot)throw new DemoException("Ez a művelet játékoskarakterhez használható.",403);
        if(character.Online&&request.Kind is not ("profession" or "recipes"))throw new DemoException("Ehhez a művelethez lépj ki a karakterrel a játékból.",409);
        if(character.PendingServiceFlags!=0)throw new DemoException("A karakteren már várakozik karakterváltoztatás. Előbb fejezd be a játékban.",409);
    }
}

/// <summary>Only target-bound durable native acknowledgements can settle a paid order.</summary>
public static class PlayerServiceReplies
{
    private static string Text(JsonElement json,string key)=>json.TryGetProperty(key,out var value)?value.ToString():"";
    private static ServiceOutcome Unknown(string? id=null)=>new("unknown","A szerver válasza ellenőrzést igényel. A SHARD-foglalás megmaradt.",id);
    public static ServiceOutcome FastForward(JsonElement root,PortalServiceOrderRow order,QuoteInfo quote,string context="")
    {
        if(Text(root,"requestId")!=order.NativeRequestId||Text(root,"accountId")!=order.ActorId)return Unknown();
        var id=Text(root,"jobId");var status=Text(root,"status");var f=quote.Request.FastForward!;
        if(f.Mode=="apply"&&context.Length>0&&Text(root,"planHash")!=context)return Unknown(id);
        if(id.Length==0||id=="0"||Text(root,"level")!=f.Level.ToString(CultureInfo.InvariantCulture)||Text(root,"gear")!=f.Gear||f.Mode=="apply"&&Text(root,"characterGuid")!=quote.CharacterId)return Unknown();
        if(status is not ("reserved" or "queued" or "applying" or "relocating" or "completed" or "failed" or "cancelled" or "expired"))return Unknown(id);
        var canCancel=root.TryGetProperty("canCancel",out var flag)&&flag.ValueKind==JsonValueKind.True;
        if(status is "failed" or "expired")return new("needs_attention","A FastForward eredménye adminellenőrzést vagy igazolt törlést igényel. A SHARD-foglalás megmaradt.",id,canCancel);
        if(status=="cancelled"&&(!root.TryGetProperty("used",out var used)||used.ValueKind!=JsonValueKind.False))return Unknown(id);
        return new(status,status=="completed"?"A FastForward művelet befejeződött. A SHARD levonva.":status=="cancelled"?"A FastForward törölve. A SHARD-foglalás felszabadult.":"A FastForward feldolgozásra vagy belépésre vár. A SHARD-foglalás megmaradt.",id,canCancel);
    }
    public static ServiceOutcome Access(JsonElement root,PortalServiceOrderRow order)
    {
        if(Text(root,"realmId")!=order.RealmId||!root.TryGetProperty("data",out var data)||Text(data,"accountId")!=order.ActorId||Text(data,"requestId")!=order.NativeRequestId||Text(data,"action")!="grant")return Unknown();
        var id=Text(data,"operationId");if(id.Length is <8 or >100)return Unknown();
        var status=Text(data,"status");
        if(status=="completed"&&data.TryGetProperty("result",out var result))
        {
            if(Text(result,"accountId")!=order.ActorId||!result.TryGetProperty("changed",out var changed)||!result.TryGetProperty("ownAccess",out var access))return Unknown(id);
            if(changed.ValueKind==JsonValueKind.False)return new("failed","A hozzáférés már megvolt; nem történt SHARD-levonás.",id);
            if(changed.ValueKind==JsonValueKind.True&&access.ValueKind==JsonValueKind.True)return new("completed","A modulhozzáférés aktiválva. A SHARD levonva.",id);
        }
        if(status=="failed")return new("failed","A hozzáférés nem aktiválódott. A SHARD-foglalás felszabadult.",id);
        return status is "queued" or "running" or "reconciling" or "interrupted"?new("queued","A hozzáférés aktiválása még ellenőrzésre vár. A SHARD-foglalás megmaradt.",id):Unknown(id);
    }
}
