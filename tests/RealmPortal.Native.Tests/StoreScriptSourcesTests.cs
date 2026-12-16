using RealmPortal.Native.Store;
using Xunit;
namespace RealmPortal.Native.Tests;

public sealed class StoreScriptSourcesTests
{
 [Fact]public void TrialScriptSourcesProveKnownSummonedBossesAndCachesWithoutItemAllowlist()
 {
  var sources=StoreScriptSources.Trial(649,StoreScriptSources.TrialScript,[34780,34780,999999],[(195631,3),(195635,3),(195665,3),(999999,3),(195632,1)]);
  Assert.Equal(631,StoreScriptSources.ContextMap(672));Assert.Equal(631,StoreScriptSources.ContextMap(673));Assert.Equal(712,StoreScriptSources.ContextMap(712));
  Assert.Equal(new[]{"go:195631","go:195635","go:195665","npc:34780"},sources.Select(x=>x.Target).Order().ToArray());
  Assert.All(sources,r=>{Assert.Empty(r.Requirements);Assert.False(r.Excluded);Assert.Equal("raid",r.Origin!.Kind);Assert.Equal(649,r.Origin.MapId);});
  var proof=StoreSources.Resolve(sources.Concat([new("creature:34780",["npc:34780"],"Jaraxxus"),new("item:47041",["creature:34780"],"Loot")]).ToArray());
  Assert.Equal("approved",proof["item:47041"].State);Assert.Equal(649,Assert.Single(proof["item:47041"].Origins!).MapId);
 }
 [Theory][InlineData(631,"instance_trial_of_the_crusader")][InlineData(649,"changed_script")][InlineData(649,"")]
 public void UnknownInstanceContractNeverCreatesScriptedSourceRoots(int map,string script)=>Assert.Empty(StoreScriptSources.Trial(map,script,[34780],[(195631,3)]));
 [Theory][InlineData(631,true)][InlineData(724,true)][InlineData(672,true)][InlineData(673,true)][InlineData(712,false)][InlineData(713,false)][InlineData(649,false)][InlineData(632,false)][InlineData(571,false)]
 public void IccTransportContextIsExcludedWhilePreIccMapsRemainAvailable(int map,bool excluded)=>Assert.Equal(excluded,StoreScriptSources.Excluded(map));
 [Fact]public void ExcludedTransportDoesNotPreventASeparateProvenOutsideSource()
 {
  var result=StoreSources.Resolve([new("icc",[],"Transport",StoreScriptSources.Excluded(672)),new("item",["icc"],"ICC loot"),new("item",[],"Quest",Origin:new("quest"))]);
  Assert.Equal("approved",result["item"].State);Assert.Equal("quest",Assert.Single(result["item"].Origins!).Kind);
 }
}
