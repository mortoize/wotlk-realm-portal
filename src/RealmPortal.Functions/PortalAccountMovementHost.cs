using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using RealmPortal.Contracts;
using RealmPortal.Dummy;
using RealmPortal.Native;
using RealmPortal.Native.Movements;
using RealmPortal.Native.Payments;
using RealmPortal.Native.Persistence;
using RealmPortal.Native.Security;

namespace RealmPortal.Functions;

public sealed class PortalAccountMovementHost
{
    public IPortalAccountMovements Service {get;}
    public PortalAccountMovementHost(PortalEngineHost portal)
    {
        var native=portal.Mode=="Native";var demoKey=native?null:RandomNumberGenerator.GetBytes(32);
        IMovementStore store=native?new MySqlMovementStore(()=>{portal.Data.Validate(portal.Native);return portal.Data;}):new MemoryMovementStore();
        SecurityProtector Protector()=>new(native?Convert.FromHexString(portal.Native.SecretsKey):demoKey!);
        Service=new AccountMovementService(store,new Gateway(portal),portal.Accounts,portal.Security,Protector,TimeProvider.System);
    }
    private sealed class Gateway(PortalEngineHost portal):IMovementGateway
    {
        public async Task<MovementAvailability> Availability(CancellationToken token)
        {var engine=await portal.GetEngineAsync(token);return engine is DummyEngine dummy?await dummy.GetMovementAvailabilityAsync(token):await((NativeBackend)engine).GetMovementAvailabilityAsync(token);}
        public async Task Authorize(PortalActor actor,CancellationToken token){var engine=await portal.GetEngineAsync(token);_ = await engine.GetSessionAsync(actor,token);}
        public async Task<MovementScope> Preview(MovementRow request,CancellationToken token)
        {
            var engine=await portal.GetEngineAsync(token);
            if(engine is DummyEngine dummy)return await dummy.PreviewAccountMovementAsync(request.SourceId,request.TargetId,request.Kind,request.Realm,request.CharacterId,token);
            var native=(NativeBackend)engine;
            var game=await native.PreviewAccountMovementAsync(request.SourceId,request.TargetId,request.Kind,request.Realm,request.CharacterId,token);
            var key=request.Domain+":"+request.SourceId;var target=request.TargetId is null?null:request.Domain+":"+request.TargetId;
            var wallet=(await new MySqlPaymentRepository(portal.Data).WalletAsync(key,token)).Wallet;
            var blockers=game.Blockers.ToList();var price=BigInteger.Parse(game.Price,CultureInfo.InvariantCulture);
            if(BigInteger.Parse(wallet.Available,CultureInfo.InvariantCulture)<price)blockers.Add("Nincs elegendő elérhető SHARD.");
            await using var db=new PortalDbContext(new DbContextOptionsBuilder<PortalDbContext>().UseMySql(portal.Data.ConnectionString,new MySqlServerVersion(Version.Parse(portal.Data.ServerVersion))).Options);
            if(request.Kind=="merge"){
                if(await db.Payments.AnyAsync(x=>(x.ActorKey==key||x.ActorKey==target)&&x.Status!="completed"&&x.Status!="failed"&&x.Status!="cancelled"&&x.Status!="expired",token)||await db.ServiceOrders.AnyAsync(x=>(x.ActorKey==key||x.ActorKey==target)&&x.ActiveTargetKey!=null,token)||await db.TradeListings.AnyAsync(x=>(x.SellerKey==key||x.SellerKey==target||x.BuyerKey==key||x.BuyerKey==target)&&x.ActiveAssetKey!=null,token)||await db.Wallets.AnyAsync(x=>(x.Id==key||x.Id==target)&&x.NeedsReview,token))blockers.Add("Előbb rendezd a függő fizetéseket, rendeléseket és piaci letéteket.");
            }else if(await db.ServiceOrders.AnyAsync(x=>x.ActorKey==key&&x.RealmId==request.Realm&&x.CharacterId==request.CharacterId&&x.ActiveTargetKey!=null,token))blockers.Add("A karakternek függő szolgáltatása van.");
            var shards=request.Kind=="merge"?BigInteger.Max(0,BigInteger.Parse(wallet.Total,CultureInfo.InvariantCulture)-price).ToString(CultureInfo.InvariantCulture):"0";
            return new(game.Characters,game.Price,shards,blockers.Distinct().ToArray(),false,false,game.PolicyRevision,game.Consequences);
        }
        public async Task Execute(MovementRow request,MovementPlan plan,CancellationToken token)
        {
            if(portal.Mode!="Dummy"||await portal.GetEngineAsync(token) is not DummyEngine dummy)throw new DemoException("A natív végrehajtás még nem elérhető.",409);
            await dummy.ExecuteAccountMovementAsync(request.Id,plan,request.Realm,request.CharacterId,token);
        }
    }
}
