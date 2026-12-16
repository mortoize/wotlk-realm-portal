namespace RealmPortal.Native.Store;

public sealed record StoreMailProof(long MailId,uint Receiver,uint Sender,string Subject,string Body,long Money,long Cod,int MessageType,int Stationery,uint? ItemGuid,int? ItemId,int? Count);
public static class StoreDelivery
{
 public static string? Confirm(IReadOnlyList<StoreMailProof> rows,uint recipient,string subject,string body,int item)
 {
  if(rows.Count!=1)return null;var row=rows[0];
  return row.MailId>0&&row.Receiver==recipient&&row.Sender==recipient&&row.Subject==subject&&row.Body==body&&row.Money==0&&row.Cod==0&&row.MessageType==0&&row.Stationery==61&&row.ItemGuid is >0&&row.ItemId==item&&row.Count==1?row.MailId.ToString(System.Globalization.CultureInfo.InvariantCulture):null;
 }
}
