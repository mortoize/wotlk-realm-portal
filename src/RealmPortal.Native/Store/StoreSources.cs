namespace RealmPortal.Native.Store;

public sealed record StoreAcquisition(string Target,string[] Requirements,string Description,bool Excluded=false);
public sealed record StoreSourceResult(string State,string Description);

/// <summary>Alternatives are OR; every prerequisite of one alternative is AND. No item-level guess establishes origin.</summary>
public static class StoreSources
{
 public static Dictionary<string,StoreSourceResult> Resolve(IReadOnlyList<StoreAcquisition> acquisitions)
 {
  if(acquisitions.Count>1_000_000)throw new InvalidDataException("The source catalog is too large.");
  var reachable=new Dictionary<string,string>(StringComparer.Ordinal);
  var pending=new Dictionary<string,List<int>>(StringComparer.Ordinal);
  var remaining=new int[acquisitions.Count];var queue=new Queue<string>();
  for(var i=0;i<acquisitions.Count;i++)
  {
   var rule=acquisitions[i];if(rule.Excluded)continue;
   var required=rule.Requirements.Distinct(StringComparer.Ordinal).ToArray();remaining[i]=required.Length;
   if(required.Length==0){if(reachable.TryAdd(rule.Target,rule.Description))queue.Enqueue(rule.Target);}
   else foreach(var key in required){if(!pending.TryGetValue(key,out var dependents))pending[key]=dependents=[];dependents.Add(i);}
  }
  while(queue.TryDequeue(out var key))
  {
   if(!pending.TryGetValue(key,out var dependents))continue;
   foreach(var index in dependents)
   {
    if(--remaining[index]!=0)continue;var rule=acquisitions[index];
    var proof=rule.Description.Length>0?rule.Description:rule.Requirements.Select(x=>reachable.GetValueOrDefault(x)).FirstOrDefault(x=>!string.IsNullOrEmpty(x))??"Loot";
    if(reachable.TryAdd(rule.Target,proof))queue.Enqueue(rule.Target);
   }
  }
  var groups=acquisitions.GroupBy(x=>x.Target,StringComparer.Ordinal).ToDictionary(x=>x.Key,x=>x.Count(),StringComparer.Ordinal);
  var blocked=new HashSet<string>(StringComparer.Ordinal);var blockedRules=new HashSet<int>();var counts=new Dictionary<string,int>(StringComparer.Ordinal);
  void BlockRule(int index)
  {
   if(!blockedRules.Add(index))return;var target=acquisitions[index].Target;counts[target]=counts.GetValueOrDefault(target)+1;
   if(counts[target]==groups[target]&&!reachable.ContainsKey(target)&&blocked.Add(target))queue.Enqueue(target);
  }
  for(var i=0;i<acquisitions.Count;i++)if(acquisitions[i].Excluded)BlockRule(i);
  while(queue.TryDequeue(out var key))if(pending.TryGetValue(key,out var dependents))foreach(var index in dependents)BlockRule(index);
  var result=new Dictionary<string,StoreSourceResult>(StringComparer.Ordinal);
  foreach(var key in groups.Keys)
   result[key]=reachable.TryGetValue(key,out var proof)?new("approved",proof):blocked.Contains(key)?new("excluded","Kizárt beszerzési forrás vagy kötelező előfeltétel."):new("review","A Pre-ICC eredet még nem igazolt.");
  return result;
 }
}
