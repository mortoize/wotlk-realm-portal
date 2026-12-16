using System.Text.RegularExpressions;
namespace RealmPortal.Contracts;

public static class StoreContentRules
{
 // Shared by native import, SQL catalog queries, purchase guards and the synthetic Store.
 public const string TestNamePattern=@"(^|[^a-z0-9])(test|testing|qatest|qa|debug|unused)([^a-z0-9]|$)|deprecated|^zzold|\[ph\]|placeholder";
 public const uint DeprecatedFlag=0x10,InternalFlagExtra=0x800;
 public static bool Allows(int quality,string name,uint flags=0,uint flagsExtra=0)=>quality is >=4 and <=7&&Safe(quality,name,flags,flagsExtra);
 public static bool Safe(int quality,string name,uint flags=0,uint flagsExtra=0)=>quality is >=0 and <=7&&!string.IsNullOrWhiteSpace(name)&&(flags&DeprecatedFlag)==0&&(flagsExtra&InternalFlagExtra)==0&&!Regex.IsMatch(name.ToLowerInvariant(),TestNamePattern,RegexOptions.CultureInvariant);
}
