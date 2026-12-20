using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RealmPortal.Contracts;
using RealmPortal.Native.Persistence;

namespace RealmPortal.Native.Movements;

public sealed class MovementRow
{
    public string Id {get;set;}="";
    public string Domain {get;set;}="";
    public string SourceId {get;set;}="";
    public string SourceName {get;set;}="";
    public string? TargetId {get;set;}
    public string? TargetName {get;set;}
    public string RequestId {get;set;}="";
    public string Kind {get;set;}="";
    public string Realm {get;set;}="";
    public string? CharacterId {get;set;}
    public string InvitationHash {get;set;}="";
    public string InvitationCipher {get;set;}="";
    public string Status {get;set;}="invitation";
    public string? PlanJson {get;set;}
    public string PlanHash {get;set;}="";
    public string SourceFingerprint {get;set;}="";
    public string TargetFingerprint {get;set;}="";
    public string SourceApproval {get;set;}="";
    public string TargetApproval {get;set;}="";
    public long CreatedTicks {get;set;}
    public long ExpiresTicks {get;set;}
    public long UpdatedTicks {get;set;}
    public int Revision {get;set;}=1;
}
public static class MovementModel
{
    public static void Configure(ModelBuilder model)
    {
        model.Entity<MovementRow>(b=>{
            b.ToTable("portal_account_movements");b.HasKey(x=>x.Id);b.Property(x=>x.Id).HasMaxLength(32);
            b.Property(x=>x.Domain).HasMaxLength(64);b.Property(x=>x.SourceId).HasMaxLength(32);b.Property(x=>x.TargetId).HasMaxLength(32);
            b.Property(x=>x.SourceName).HasMaxLength(17);b.Property(x=>x.TargetName).HasMaxLength(17);b.Property(x=>x.RequestId).HasMaxLength(100);
            b.Property(x=>x.Kind).HasMaxLength(16);b.Property(x=>x.Realm).HasMaxLength(32);b.Property(x=>x.CharacterId).HasMaxLength(32);
            b.Property(x=>x.InvitationHash).HasMaxLength(64);b.Property(x=>x.InvitationCipher).HasColumnType("text");b.Property(x=>x.PlanJson).HasColumnType("longtext");
            b.Property(x=>x.Status).HasMaxLength(32);b.Property(x=>x.Revision).IsConcurrencyToken();
            b.Property(x=>x.PlanHash).HasMaxLength(64);b.Property(x=>x.SourceFingerprint).HasMaxLength(64);b.Property(x=>x.TargetFingerprint).HasMaxLength(64);
            b.Property(x=>x.SourceApproval).HasMaxLength(64);b.Property(x=>x.TargetApproval).HasMaxLength(64);
            b.HasIndex(x=>new{x.Domain,x.SourceId,x.RequestId}).IsUnique();b.HasIndex(x=>x.InvitationHash).IsUnique();
            b.HasIndex(x=>new{x.Domain,x.SourceId,x.CreatedTicks,x.Id});b.HasIndex(x=>new{x.Domain,x.TargetId,x.CreatedTicks,x.Id});
        });
    }
}
public interface IMovementStore
{
    Task<MovementRow> Create(PortalActor actor,MovementRow row,long now,CancellationToken token);
    Task<MovementRow> Join(PortalActor actor,string hash,long now,CancellationToken token);
    Task<MovementRow> Find(PortalActor actor,string id,CancellationToken token);
    Task<(MovementRow[] Rows,int Total)> Browse(PortalActor actor,int page,CancellationToken token);
    Task<MovementRow> Change(PortalActor actor,string id,int revision,string action,Action<MovementRow> change,long now,CancellationToken token);
}
public static class MovementRules
{
    public static bool Participant(PortalActor actor,MovementRow row)=>actor.AuthDomainId==row.Domain&&(actor.AccountId==row.SourceId||actor.AccountId==row.TargetId);
    public static bool Terminal(MovementRow row)=>row.Status is "completed" or "cancelled";
    public static T Copy<T>(T value)=>JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value))!;
    public static DemoException Missing()=>new("A kérelem nem található.",404);
    public static void Same(MovementRow old,MovementRow value){if(old.Kind!=value.Kind||old.Realm!=value.Realm||old.CharacterId!=value.CharacterId)throw new DemoException("A kérés azonosítója már más adatokhoz tartozik.",409);}
    public static void Join(PortalActor actor,MovementRow row,long now)
    {
        if(row.Domain!=actor.AuthDomainId||row.ExpiresTicks<=now||Terminal(row)||row.SourceId==actor.AccountId||row.TargetId is not null&&row.TargetId!=actor.AccountId)throw Missing();
        if(row.TargetId is not null)return;
        row.TargetId=actor.AccountId;row.TargetName=actor.Name;row.Status="review";row.Revision++;row.UpdatedTicks=now;
    }
    public static void Change(PortalActor actor,MovementRow row,int revision,Action<MovementRow> change,long now)
    {
        if(!Participant(actor,row))throw Missing();
        if(row.Revision!=revision)throw new DemoException("A kérelem megváltozott. Frissítsd az adatokat.",409);
        if(Terminal(row)||row.ExpiresTicks<=now&&row.Status!="executing")throw new DemoException("Ez a kérelem már lezárult vagy lejárt.",409);
        change(row);row.Revision++;row.UpdatedTicks=now;
    }
}
public sealed class MySqlMovementStore(Func<PortalDataOptions> options):IMovementStore
{
    private PortalDbContext Context(){var o=options();return new(new DbContextOptionsBuilder<PortalDbContext>().UseMySql(o.ConnectionString,new MySqlServerVersion(Version.Parse(o.ServerVersion))).Options);}
    private async Task<T> Write<T>(Func<PortalDbContext,Task<T>> action,CancellationToken token)
    {
        await using var db=Context();await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted,token);
        _=(await db.Configurations.FromSqlRaw("SELECT * FROM portal_configuration WHERE Id=1 FOR UPDATE").ToArrayAsync(token)).Single();
        var result=await action(db);await db.SaveChangesAsync(token);await tx.CommitAsync(token);return result;
    }
    private static void Audit(PortalDbContext db,PortalActor actor,MovementRow row,string action,long now)
    {
        var id=Guid.NewGuid().ToString("N");
        var realm=row.Kind=="merge"?"global":row.Realm;
        db.Receipts.Add(new(){Id="movement:"+id,ActorId=actor.AccountId,RequestId="movement-"+id,Hash=row.PlanHash,RealmId=realm,CharacterId=row.CharacterId,Action="Account:"+row.Kind+":"+action,Status=row.Status,Message="A kérelem állapota frissült.",AtTicks=now,ContextJson=JsonSerializer.Serialize(new{row.Id,row.Domain,row.SourceId,row.TargetId,row.PlanHash,row.Revision,plan=action=="preview"?row.PlanJson:null})});
        db.Audit.Add(new(){Actor=actor.Name,RealmId=realm,Action="Account:"+row.Kind+":"+action,Result=row.Status,AtTicks=now});
    }
    public Task<MovementRow> Create(PortalActor actor,MovementRow row,long now,CancellationToken token)=>Write(async db=>{
        var old=await db.AccountMovements.SingleOrDefaultAsync(x=>x.Domain==row.Domain&&x.SourceId==row.SourceId&&x.RequestId==row.RequestId,token);
        if(old is not null){MovementRules.Same(old,row);return old;}
        if(await db.AccountMovements.CountAsync(x=>x.Domain==row.Domain&&x.SourceId==row.SourceId&&x.Status!="cancelled"&&x.Status!="completed"&&x.ExpiresTicks>now,token)>=10)throw new DemoException("Elérted a függő kérelmek korlátját.",409);
        db.AccountMovements.Add(row);Audit(db,actor,row,"invite",now);return row;
    },token);
    public Task<MovementRow> Join(PortalActor actor,string hash,long now,CancellationToken token)=>Write(async db=>{
        var row=await db.AccountMovements.SingleOrDefaultAsync(x=>x.InvitationHash==hash&&x.Domain==actor.AuthDomainId,token)??throw MovementRules.Missing();
        var revision=row.Revision;MovementRules.Join(actor,row,now);if(row.Revision!=revision)Audit(db,actor,row,"join",now);return row;
    },token);
    public async Task<MovementRow> Find(PortalActor actor,string id,CancellationToken token)
    {await using var db=Context();var row=await db.AccountMovements.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id&&x.Domain==actor.AuthDomainId&&(x.SourceId==actor.AccountId||x.TargetId==actor.AccountId),token);return row??throw MovementRules.Missing();}
    public async Task<(MovementRow[] Rows,int Total)> Browse(PortalActor actor,int page,CancellationToken token)
    {await using var db=Context();var q=db.AccountMovements.AsNoTracking().Where(x=>x.Domain==actor.AuthDomainId&&(x.SourceId==actor.AccountId||x.TargetId==actor.AccountId));var count=await q.CountAsync(token);var actual=Math.Min(page,Math.Max(1,(count+24)/25));return(await q.OrderByDescending(x=>x.CreatedTicks).ThenBy(x=>x.Id).Skip((actual-1)*25).Take(25).ToArrayAsync(token),count);}
    public Task<MovementRow> Change(PortalActor actor,string id,int revision,string action,Action<MovementRow> change,long now,CancellationToken token)=>Write(async db=>{
        var row=await db.AccountMovements.SingleOrDefaultAsync(x=>x.Id==id,token)??throw MovementRules.Missing();MovementRules.Change(actor,row,revision,change,now);Audit(db,actor,row,action,now);return row;
    },token);
}
/// <summary>Process-local state selected only in explicit Dummy mode.</summary>
public sealed class MemoryMovementStore:IMovementStore
{
    private readonly object gate=new();private readonly List<MovementRow> rows=[];
    public Task<MovementRow> Create(PortalActor actor,MovementRow row,long now,CancellationToken token){token.ThrowIfCancellationRequested();lock(gate){var old=rows.SingleOrDefault(x=>x.Domain==row.Domain&&x.SourceId==row.SourceId&&x.RequestId==row.RequestId);if(old is not null){MovementRules.Same(old,row);return Task.FromResult(MovementRules.Copy(old));}if(rows.Count(x=>x.Domain==row.Domain&&x.SourceId==row.SourceId&&!MovementRules.Terminal(x)&&x.ExpiresTicks>now)>=10)throw new DemoException("Elérted a függő kérelmek korlátját.",409);rows.Add(MovementRules.Copy(row));return Task.FromResult(MovementRules.Copy(row));}}
    public Task<MovementRow> Join(PortalActor actor,string hash,long now,CancellationToken token){token.ThrowIfCancellationRequested();lock(gate){var row=rows.SingleOrDefault(x=>x.InvitationHash==hash&&x.Domain==actor.AuthDomainId)??throw MovementRules.Missing();MovementRules.Join(actor,row,now);return Task.FromResult(MovementRules.Copy(row));}}
    public Task<MovementRow> Find(PortalActor actor,string id,CancellationToken token){token.ThrowIfCancellationRequested();lock(gate)return Task.FromResult(MovementRules.Copy(rows.SingleOrDefault(x=>x.Id==id&&MovementRules.Participant(actor,x))??throw MovementRules.Missing()));}
    public Task<(MovementRow[] Rows,int Total)> Browse(PortalActor actor,int page,CancellationToken token){token.ThrowIfCancellationRequested();lock(gate){var all=rows.Where(x=>MovementRules.Participant(actor,x)).OrderByDescending(x=>x.CreatedTicks).ThenBy(x=>x.Id).ToArray();var actual=Math.Min(page,Math.Max(1,(all.Length+24)/25));return Task.FromResult((MovementRules.Copy(all.Skip((actual-1)*25).Take(25).ToArray()),all.Length));}}
    public Task<MovementRow> Change(PortalActor actor,string id,int revision,string action,Action<MovementRow> change,long now,CancellationToken token){token.ThrowIfCancellationRequested();lock(gate){var row=rows.SingleOrDefault(x=>x.Id==id)??throw MovementRules.Missing();var value=MovementRules.Copy(row);MovementRules.Change(actor,value,revision,change,now);rows[rows.IndexOf(row)]=value;return Task.FromResult(MovementRules.Copy(value));}}
}
