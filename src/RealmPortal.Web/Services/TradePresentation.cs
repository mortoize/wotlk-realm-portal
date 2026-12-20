using System.Globalization;
using System.Numerics;
namespace RealmPortal.Web.Services;
public static class TradePresentation
{
 public static string Status(string status)=>status switch{"reserving"=>"Letétbe helyezés","active"=>"Aktív hirdetés","sale-pending"=>"Átadás folyamatban","sold"=>"Eladva","return-pending"=>"Visszaadás folyamatban","returned"=>"Visszaadva","rejected"=>"Elutasítva",_=>status};
 public static string Quantity(string kind,string value)=>kind=="gold"?(BigInteger.Parse(value,CultureInfo.InvariantCulture)/10000)+"g "+(BigInteger.Parse(value,CultureInfo.InvariantCulture)%10000/100)+"s "+(BigInteger.Parse(value,CultureInfo.InvariantCulture)%100)+"c":value;
}
