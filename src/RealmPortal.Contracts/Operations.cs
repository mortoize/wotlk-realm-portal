namespace RealmPortal.Contracts;

public sealed record OperationLogQuery(string Kind="operations",string Realm="all",string Search="",string Status="all",int Page=1,int PageSize=25,bool Descending=true,DateTimeOffset? From=null,DateTimeOffset? To=null,string Actor="",string Character="",string TargetAccount="");
public sealed record OperationLogEntry(string Id,string Kind,string RealmId,string Actor,string? ActorId,string Action,string Status,string? CharacterId,string Reason,string Result,DateTimeOffset At,string? RequestId=null,string? NativeJobId=null,string? CharacterName=null,string? TargetAccountId=null,string? TargetAccountName=null);
public sealed record OperationLogPage(OperationLogEntry[] Rows,int Total,int Page,int PageSize,int Pages);
public interface IPortalOperations {Task<OperationLogPage> GetOperationLogAsync(PortalActor actor,OperationLogQuery query,CancellationToken token=default);}
public static class OperationLogRules
{
 public static void Validate(OperationLogQuery query){if(query.Kind is not("operations" or "audit")||query.Search is null||query.Search.Length>100||query.Status is null||query.Status.Length>40||query.Realm is null||query.Realm.Length>32||query.Page<1||query.PageSize is not(10 or 25 or 50)||query.From>query.To||new[]{query.Actor,query.Character,query.TargetAccount}.Any(x=>x is null||x.Length>100)||query.Kind=="audit"&&(query.Character.Length>0||query.TargetAccount.Length>0))throw new DemoException("Érvénytelen naplószűrés.");}
}
