using RealmPortal.Contracts;
namespace RealmPortal.Native.Store;

public sealed record StoreAcquisition(string Target,string[] Requirements,string Description,bool Excluded=false,StoreOrigin? Origin=null);
public sealed record StoreSourceResult(string State,string Description,StoreOrigin[]? Origins=null);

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
  var originSets=new Dictionary<string,HashSet<StoreOrigin>>(StringComparer.Ordinal);
  var inherited=new Dictionary<string,List<string>>(StringComparer.Ordinal);
  void AddOrigin(string target,StoreOrigin origin)
  {
   if(!originSets.TryGetValue(target,out var set))originSets[target]=set=[];
   if(set.Add(origin)){if(set.Count>512)throw new InvalidDataException("Too many Store source alternatives.");queue.Enqueue(target);}
  }
  foreach(var rule in acquisitions.Where(r=>!r.Excluded&&r.Requirements.All(reachable.ContainsKey)))
  {
   if(rule.Origin is {} origin)AddOrigin(rule.Target,origin);
   else if(rule.Requirements.FirstOrDefault() is {} primary){if(!inherited.TryGetValue(primary,out var targets))inherited[primary]=targets=[];targets.Add(rule.Target);}
  }
  while(queue.TryDequeue(out var source))
  {
   if(!inherited.TryGetValue(source,out var targets)||!originSets.TryGetValue(source,out var origins))continue;
   foreach(var target in targets)foreach(var origin in origins.ToArray())AddOrigin(target,origin);
  }
  var result=new Dictionary<string,StoreSourceResult>(StringComparer.Ordinal);
  foreach(var key in groups.Keys)
   result[key]=reachable.TryGetValue(key,out var proof)?new("approved",proof,originSets.TryGetValue(key,out var os)?os.OrderBy(x=>x.Kind).ThenBy(x=>x.MapId).ThenBy(x=>x.Triumph).ThenBy(x=>x.Frost).ToArray():null):blocked.Contains(key)?new("excluded","Kizárt beszerzési forrás vagy kötelező előfeltétel."):new("review","A Pre-ICC eredet még nem igazolt.");
  return result;
 }
}
