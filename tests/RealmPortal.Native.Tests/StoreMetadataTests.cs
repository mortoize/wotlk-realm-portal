using RealmPortal.Native.Store;
using RealmPortal.Contracts;
using Xunit;
namespace RealmPortal.Native.Tests;
public sealed class StoreMetadataTests
{
 private static void Dbc(string root,string name,int fields,params Dictionary<int,int>[] records)
 {
  using var file=File.Create(Path.Combine(root,name+".dbc"));using var writer=new BinaryWriter(file);
  writer.Write(0x43424457);writer.Write(records.Length);writer.Write(fields);writer.Write(fields*4);writer.Write(1);
  foreach(var record in records)for(var field=0;field<fields;field++)writer.Write(record.GetValueOrDefault(field));writer.Write((byte)0);
 }
 [Fact] public void StoreMetadataReadsWotlkEffectItemAndCostColumnsAndSkipsTheLearningWrapper()
 {
  var root=Path.Combine(Path.GetTempPath(),"realmportal-store-"+Guid.NewGuid());Directory.CreateDirectory(root);
  try
  {
   Dbc(root,"Spell",234,new Dictionary<int,int>(){[0]=100,[71]=24,[107]=777,[52]=22},new Dictionary<int,int>(){[0]=200,[71]=36,[116]=333});
   Dbc(root,"ItemExtendedCost",16,new Dictionary<int,int>(){[0]=9,[4]=47241,[9]=50});Dbc(root,"AreaTable",36,new Dictionary<int,int>(){[0]=8,[1]=571});
   Dbc(root,"Map",66,new Dictionary<int,int>(){[0]=571,[2]=0});
   var data=new StoreMetadata(root);Assert.Equal(777,data.Spells[100].Items[0]);Assert.Equal(22,Assert.Single(data.Spells[100].Reagents));Assert.Equal(47241,data.Costs[9].Items[0]);Assert.Equal(50,data.Costs[9].Counts[0]);Assert.False(data.Costs[9].OtherCurrency);Assert.Equal(571,data.Areas[8]);
   Assert.Equal(444,data.Learned([483,444],[0,6]));Assert.Equal(333,data.Learned([200],[0]));Assert.Equal(0,data.Learned([483],[6]));
  }
  finally{Directory.Delete(root,true);}
 }
 [Fact] public void StoreMetadataRejectsMissingAndWrongVersionFiles()
 {
  Assert.Equal(503,Assert.Throws<DemoException>(()=>new StoreMetadata("")).StatusCode);
  var root=Path.Combine(Path.GetTempPath(),"realmportal-store-"+Guid.NewGuid());Directory.CreateDirectory(root);
  try{Dbc(root,"Spell",233,new Dictionary<int,int>(){[0]=1});Assert.Throws<InvalidDataException>(()=>new StoreMetadata(root));}finally{Directory.Delete(root,true);}
 }
}
