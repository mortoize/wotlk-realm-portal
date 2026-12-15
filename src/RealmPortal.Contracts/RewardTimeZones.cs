namespace RealmPortal.Contracts;

public static class RewardTimeZones
{
 public static IReadOnlyList<string> Ids {get;}=TimeZoneInfo.GetSystemTimeZones()
  .Select(z=>TimeZoneInfo.TryConvertWindowsIdToIanaId(z.Id,out var id)?id!:z.Id)
  .Append("UTC").Append("Europe/Budapest").Distinct(StringComparer.Ordinal)
  .OrderBy(id=>id=="UTC"?0:id=="Europe/Budapest"?1:2).ThenBy(id=>id,StringComparer.Ordinal).ToArray();
}
