namespace RealmPortal.Native.Persistence;

// null means no filter; an empty set means a resolved filter with no matches.
public sealed record OperationLogSelection(string[]? ActorIds=null,string[]? ActorNames=null,string[]? CharacterKeys=null,string[]? OwnerCharacterKeys=null,string? AuditActorTerm=null)
{
 public bool Matches(RealmPortal.Contracts.OperationLogEntry row)=>
  (ActorIds is null||(row.Kind=="audit"?ActorNames?.Contains(row.Actor)==true||AuditActorTerm is not null&&row.Actor.Contains(AuditActorTerm,StringComparison.OrdinalIgnoreCase):ActorIds.Contains(row.ActorId??"")))&&
  (CharacterKeys is null||CharacterKeys.Contains(row.RealmId+":"+row.CharacterId))&&
  (OwnerCharacterKeys is null||OwnerCharacterKeys.Contains(row.RealmId+":"+row.CharacterId));
}
