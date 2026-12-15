using System.Globalization;
using System.Numerics;

namespace RealmPortal.Contracts;

/// <summary>Independent SHARD tariffs for supported services and FastForward profiles.</summary>
public static class ServicePricing
{
    public static readonly string[] ServiceKeys = ["ff", "recipes", "profession", "rename", "customize", "race", "faction", "transfer", "merge", "dm", "pb"];
    public static readonly string[] FlatKeys = ["rename", "customize", "race", "faction", "transfer", "merge", "dm", "pb", "recipeUnit", "professionBase"];
    public static readonly (int Level, string Gear)[] Profiles = [(60,"normal"),(60,"pre-raid"),(70,"normal"),(70,"heroic"),(70,"pre-raid"),(80,"normal"),(80,"heroic"),(80,"pre-raid")];
    public static string Key(int level, string gear) => $"ff:{level}:{gear}";
    public static string Amount(string? raw)
    {
        if (string.IsNullOrEmpty(raw) || raw.Length > 60 || raw.Any(c => c is < '0' or > '9') || !BigInteger.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out _))
            throw new DemoException("Nem negatív egész SHARD-érték szükséges.");
        return raw;
    }
    public static Dictionary<string,string> Complete(IReadOnlyDictionary<string,string> prices)
    {
        var result = new Dictionary<string,string>(prices);
        var legacy = BigInteger.Parse(Amount(prices.GetValueOrDefault("ff") ?? "0"), CultureInfo.InvariantCulture);
        foreach (var key in FlatKeys) result.TryAdd(key,"0");
        foreach (var (level,gear) in Profiles)
            result.TryAdd(Key(level,gear),(legacy==0?BigInteger.Zero:BigInteger.Max(0,legacy+(level==60?-6:level==70?-3:0)+(gear=="pre-raid"?4:gear=="heroic"?2:0))).ToString(CultureInfo.InvariantCulture));
        return result;
    }
    public static Dictionary<string,bool> CompleteServices(IReadOnlyDictionary<string,bool> services)
    {
        var result = new Dictionary<string,bool>(services);
        foreach (var key in ServiceKeys) result.TryAdd(key,false);
        return result;
    }
    public static string FastForward(IReadOnlyDictionary<string,string> prices, int level, string gear)
    {
        if (!Profiles.Contains((level,gear))) throw new DemoException("Érvénytelen FastForward kombináció.");
        return Amount(Complete(prices)[Key(level,gear)]);
    }
    public static void Validate(IReadOnlyDictionary<string,string> prices, IReadOnlyDictionary<string,bool> services)
    {
        var allowed = FlatKeys.Concat(Profiles.Select(p=>Key(p.Level,p.Gear))).Append("ff").ToHashSet(StringComparer.Ordinal);
        if (prices.Keys.Any(k=>!allowed.Contains(k)) || services.Keys.Any(k=>!ServiceKeys.Contains(k))) throw new DemoException("Ismeretlen szolgáltatás.");
        foreach (var value in prices.Values) Amount(value);
    }
}
