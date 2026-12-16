using System.Globalization;
using System.Text.Json;
using RealmPortal.Contracts;
namespace RealmPortal.Native.Store;
public static class StoreFfPlans
{
 public static StoreSetDefinition Parse(JsonElement root,string? expectedCharacter,FastForwardOptions? expected)
 {
  try{
  string Text(string name)=>root.TryGetProperty(name,out var v)?v.ToString():"";
  if(Text("ok")!="True"&&Text("ok")!="true"||expectedCharacter is not null&&Text("characterGuid")!=expectedCharacter||expected is not null&&(Text("status")!="preview"||Text("level")!=expected.Level.ToString(CultureInfo.InvariantCulture)||Text("gear")!=expected.Gear)||!root.TryGetProperty("items",out var items)||items.ValueKind!=JsonValueKind.Array||items.GetArrayLength() is <1 or >36)throw new DemoException("A FastForward gearterve nem értelmezhető.",422);
  var expectedSpec=expected?.Spec switch{"Blood tank"=>"blood","Feral Cat"=>"cat","Feral Bear"=>"bear",null=>null,_=>expected.Spec.ToLowerInvariant().Replace(' ','-')};
  if(expected is not null&&Text("spec").Replace("deathknight.","death-knight.",StringComparison.Ordinal)!=expected.ClassKey+"."+expectedSpec)throw new DemoException("A FastForward gearterve nem értelmezhető.",422);
  var lines=items.EnumerateArray().Select(x=>new StoreSetLine(x.GetProperty("item").GetInt32(),1,"Slot "+x.GetProperty("slot").GetInt32())).ToArray();
  if(lines.Any(x=>x.ItemId<1))throw new DemoException("A FastForward gearterve hibás itemet tartalmaz.",422);
  var spec=Text("spec");var nativeClass=spec.Split('.')[0].ToLowerInvariant();var classKey=expected?.ClassKey??(nativeClass=="deathknight"?"death-knight":nativeClass);if(!CatalogRules.Classes.ContainsKey(classKey))classKey="all";
  var label="FastForward · "+spec+" · "+Text("level")+" · "+Text("gear");return new(Guid.NewGuid().ToString("N"),label,ClassKey:classKey,Spec:spec,Origin:label,Lines:lines);
  }catch(Exception e)when(e is InvalidOperationException or KeyNotFoundException or FormatException or OverflowException){throw new DemoException("A FastForward gearterve nem értelmezhető.",422);}
 }
}
