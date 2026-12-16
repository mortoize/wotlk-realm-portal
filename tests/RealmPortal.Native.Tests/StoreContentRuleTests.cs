using RealmPortal.Contracts;
using Xunit;
namespace RealmPortal.Native.Tests;
public sealed class StoreContentRuleTests
{
 [Theory][InlineData(-1,false)][InlineData(0,false)][InlineData(1,false)][InlineData(2,false)][InlineData(3,false)][InlineData(4,true)][InlineData(5,true)][InlineData(6,true)][InlineData(7,true)][InlineData(8,false)]
 public void StoreAllowsOnlyEpicThroughHeirloomAcrossEveryCategory(int quality,bool expected)=>Assert.Equal(expected,StoreContentRules.Allows(quality,"Ordinary item"));
 [Theory][InlineData("TEST 1H Benediction")][InlineData("Ring of Critical Testing 3")][InlineData("QATest +1000 Spell Dmg Ring")][InlineData("QA Test Ring")][InlineData("zzoldSwift Warstrider")][InlineData("Mandokir's Sting DEPRECATED")][InlineData("Blessed Qiraji Staff UNUSED")][InlineData("[PH] Mount")][InlineData("Debug Sword")][InlineData("Placeholder Armor")]
 public void StoreRejectsCaseInsensitiveTestAndObsoleteMarkers(string name){Assert.False(StoreContentRules.Allows(4,name));Assert.False(StoreContentRules.Allows(5,name.ToUpperInvariant()));}
 [Theory][InlineData("Hatestrike")][InlineData("Contest Winner's Tabard")][InlineData("Testament of the Protector")][InlineData("Torch of Holy Fire")]
 public void StoreDoesNotMistakeNormalWordsForTestMarkers(string name)=>Assert.True(StoreContentRules.Allows(4,name));
 [Theory][InlineData(16u,0u,false)][InlineData(0u,2048u,false)][InlineData(4096u,8192u,true)]
 public void StoreRejectsNativeDeprecatedAndInternalFlagsButKeepsNormalFlags(uint flags,uint extra,bool expected)=>Assert.Equal(expected,StoreContentRules.Allows(4,"Unmarked item",flags,extra));
}
