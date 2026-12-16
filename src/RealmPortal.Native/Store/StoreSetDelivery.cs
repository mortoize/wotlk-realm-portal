namespace RealmPortal.Native.Store;
public static class StoreSetDelivery
{
 public static StoreStack[][] Parts(StoreStack[] stacks)=>stacks.Chunk(12).ToArray();
 public static string? Confirm(IReadOnlyList<StoreMailProof> rows,StoreStack[] expected,uint recipient,string subject,string body)
 {
  if(rows.Count!=expected.Length||rows.Count==0||rows.Select(x=>x.MailId).Distinct().Count()!=1||rows.Any(x=>x.MailId<=0||x.Receiver!=recipient||x.Sender!=recipient||x.Subject!=subject||x.Body!=body||x.Money!=0||x.Cod!=0||x.MessageType!=0||x.Stationery!=61||x.ItemGuid is null or 0||x.ItemId is null||x.Count is null)||rows.Select(x=>x.ItemGuid).Distinct().Count()!=rows.Count)return null;
  var actual=rows.Select(x=>new StoreStack(x.ItemId!.Value,x.Count!.Value)).OrderBy(x=>x.ItemId).ThenBy(x=>x.Count).ToArray();var wanted=expected.OrderBy(x=>x.ItemId).ThenBy(x=>x.Count).ToArray();return actual.SequenceEqual(wanted)?"mail:"+rows[0].MailId:null;
 }
}
