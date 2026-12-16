namespace RealmPortal.Native.Store;

public static class StoreFaction
{
 private const long AllianceRaces=1101,HordeRaces=690;
 private static int Allowed(uint flagsExtra,long races)
 {
  var teams=(flagsExtra&3) switch{1=>2,2=>1,3=>0,_=>3};
  if(races>0)teams&=((races&AllianceRaces)!=0?1:0)|((races&HordeRaces)!=0?2:0);
  return teams;
 }
 public static string Label(uint flagsExtra,long races)=>Allowed(flagsExtra,races) switch{1=>"Alliance",2=>"Horde",0=>"Unavailable",_=>""};
 public static bool Allows(uint flagsExtra,long races,int race)
 {
  if(race is <1 or >11)return false;var bit=1L<<(race-1);var team=(bit&AllianceRaces)!=0?1:(bit&HordeRaces)!=0?2:0;
  return team!=0&&(Allowed(flagsExtra,races)&team)!=0&&(races<=0||(races&bit)!=0);
 }
}
