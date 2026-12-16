namespace RealmPortal.Native.Store;

public sealed record StoreSpell(int Id,int[] Effects,int[] Items,int[] Triggers,int[] Reagents,string Name="");
public sealed record StoreExtendedCost(int[] Items,int[] Counts,bool OtherCurrency);
public sealed class StoreMetadata
{
 public Dictionary<int,StoreSpell> Spells{get;}=[];
 public Dictionary<int,StoreExtendedCost> Costs{get;}=[];
 public Dictionary<int,int> Areas{get;}=[];
 public Dictionary<int,string> AreaNames{get;}=[];
 public Dictionary<int,(int Type,string Name)> Maps{get;}=[];
 public StoreMetadata(string root)
 {
  foreach(var row in NativeArmoryData.Wdbc.Read(root,"Spell",234))
   Spells[row.I(0)]=new(row.I(0),Enumerable.Range(71,3).Select(row.I).ToArray(),Enumerable.Range(107,3).Select(row.I).ToArray(),Enumerable.Range(116,3).Select(row.I).ToArray(),Enumerable.Range(52,8).Select(row.I).Where(x=>x>0).ToArray(),row.S(136));
  foreach(var row in NativeArmoryData.Wdbc.Read(root,"ItemExtendedCost",16))Costs[row.I(0)]=new(Enumerable.Range(4,5).Select(row.I).ToArray(),Enumerable.Range(9,5).Select(row.I).ToArray(),row.U(1)>0||row.U(2)>0);
  foreach(var row in NativeArmoryData.Wdbc.Read(root,"AreaTable",36)){Areas[row.I(0)]=row.I(1);AreaNames[row.I(0)]=row.S(11);}
  foreach(var row in NativeArmoryData.Wdbc.Read(root,"Map",66))Maps[row.I(0)]=(row.I(2),row.S(5));
  if(Spells.Count==0||Costs.Count==0||Maps.Count==0)throw new RealmPortal.Contracts.DemoException("A Store katalógusához a megfelelő Spell.dbc és ItemExtendedCost.dbc szükséges.",503);
 }
 public int Learned(int[] spells,int[] triggers)
 {
  for(var i=0;i<spells.Length;i++)if(triggers[i]==6&&spells[i]>0&&spells[i]!=483)return spells[i];
  foreach(var id in spells)if(Spells.TryGetValue(id,out var spell))for(var i=0;i<3;i++)if(spell.Effects[i]==36&&spell.Triggers[i]>0)return spell.Triggers[i];
  return 0;
 }
}
