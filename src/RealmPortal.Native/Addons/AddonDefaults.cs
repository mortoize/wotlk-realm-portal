using RealmPortal.Contracts;
namespace RealmPortal.Native.Addons;
public static class AddonDefaults
{
    public const int Version = 2;
    private static readonly (int Version, AddonSource Source)[] Entries = [
        (1, new("ae411a0e05833050357da66b71bdada3","GuildDKP-WOTLK","ElvUI_GuildDKP","","Raid","GuildDKP-WOTLK-*.zip", true, 0)),
        (1, new("14a3fddc980c09c51c92abfaee51fe98","GRM-WOTLK","ElvUI_GRM","","Utilities","GRM-WOTLK-*.zip", true, 10)),
        (1, new("10edee0ed49e5541c19e7443c18e30ac","GearLens-WOTLK","ElvUI_GearLens","","UI","GearLens-WOTLK-*.zip", true, 20)),
        (1, new("f4f64afde65cd8ee6ff1a3211440571d","CarboniteRevisited-WOTLK","ElvUI_CarboniteRevisited","","UI","CarboniteRevisited-WOTLK-*.zip", true, 30)),
        (1, new("1a979c6eacf1e83737f8bb1ddef9d91c","RoleUISync-WOTLK","RoleUISync","","UI","RoleUISync-WOTLK-*.zip", true, 40)),
        (1, new("934e9dc8ceac98a355249e1a88af072e","InspectData-WOTLK","ElvUI_InspectData","","UI","InspectData-WOTLK-*.zip", true, 50)),
        (1, new("d35532c8ac8475fe55082fc0d42b4c9e","PlayerAlias-WOTLK","ElvUI_PlayerAlias","","Utilities","PlayerAlias-WOTLK-*.zip", true, 60)),
        (1, new("65869012fbc8bd3ce3befa672bf4dca2","DeathRollMate-WOTLK","DeathRollMate","","Utilities","DeathRollMate-WOTLK-*.zip", true, 70)),
        (1, new("5717c7402dfacd91c951cfed100e4c43","RaidFails-WOTLK","Mortoizes_RaidFails","","Raid","RaidFails-WOTLK-*.zip", true, 80)),
        (1, new("f04be1891740b43ec42bc70a9fa6106e","RaidHelper-WOTLK","Mortoizes_RaidHelper","","Raid","RaidHelper-WOTLK-*.zip", true, 90)),
        (1, new("8e889742e84fe24e360c788d2fd0802f","AutoFlood-WOTLK","Mortoizes_AutoFlood","","Utilities","AutoFlood-WOTLK-*.zip", true, 100)),
        (1, new("acf7afadd8a24ff4ffda02c460e75f58","Auctions-WOTLK","Mortoizes_Auctions","","Utilities","Auctions-WOTLK-*.zip", true, 110)),
        (1, new("5802e7e8f2db5f9b95ab4f98d0ad1ae4","WhisperHelper-WOTLK","Mortoizes_WhisperHelper","","Utilities","WhisperHelper-WOTLK-*.zip", true, 120)),
        (1, new("89233e8491e1c467483985b4f53e0f6e","StabilityMonitor-WOTLK","MortoizeStabilityMonitor","","Utilities","StabilityMonitor-WOTLK-*.zip", true, 130)),
        (1, new("d151e00a0df54439602056ac8d2ec946","DataStore-WOTLK","DataStore-WOTLK","","Library","DataStore-WOTLK-*.zip", true, 140)),
        (1, new("95315aea24d096c469352f54cf0841a0","ElvUI","ElvUI","","UI","ElvUI-*.zip", true, 150)),
        (1, new("e353c5a7157be6e1e57551acc520c0be","Cell-WotLK","Cell-WotLK","","Raid","Cell-WotLK-*.zip", true, 160)),
        (1, new("e3cc9e64fe24d22423aedc5858b3f633","RaidCooldowns-WOTLK","Mortoizes_RaidCooldowns","","Raid","RaidCooldowns-WOTLK-*.zip", true, 170)),
        (1, new("69d508a0312745d1442354deb523e2af","WeakAuras-WotLK","WeakAuras-WotLK","","UI","WeakAuras-WotLK-*.zip", true, 180)),
        (1, new("e8bce1d2bce3b304cea62dd8afc850bd","DBM-Warmane","DBM-Warmane","","Raid","DBM-Warmane-*.zip", true, 190)),
        (1, new("d2125df623f748a52757f0e88dd5c1fb","ElvUI_AddOnSkins","ElvUI_AddOnSkins","","UI","ElvUI_AddOnSkins-*.zip", true, 200)),
        (1, new("94457d1fe1c9a46e45441b3e258051f0","ElvUI_ProjectZidras","ElvUI_ProjectZidras","","UI","ElvUI_ProjectZidras-*.zip", true, 210)),
        (1, new("b7526ef2b1964d4772b91f4d08811bda","WotLK-RSA","WotLK-RSA","","Combat","WotLK-RSA-*.zip", true, 220)),
        (1, new("3a776a11c8bf1c365613be0f95d175a4","LibGetFrame","LibGetFrame","","Library","LibGetFrame-*.zip", true, 230)),
        (1, new("fa3cdd674a736f126133cc75d6f9e43f","RealmTools-WOTLK","RealmTools-WOTLK","","Utilities","RealmTools-*.zip", true, 240)),
        (2, new("0bf2bbae950943a346ac1f1fc951d42a","ElvUI_Enhanced","ElvUI_Enhanced","","UI","ElvUI_Enhanced-*.zip", true, 250)),
        (2, new("2373d66a2607876310456d0c3d22aab2","ElvUI_CustomTweaks","ElvUI_CustomTweaks","","UI","ElvUI_CustomTweaks-*.zip", true, 260)),
        (2, new("6fbbdd6da85c2e08ac38c515a0c7f324","ElvUI_DTBars2","ElvUI_DTBars2","","UI","ElvUI_DTBars2-*.zip", true, 270)),
        (2, new("5ad6fb88f53b1165f6ac0b690f5c76d0","ElvUI_MicrobarEnhancement","ElvUI_MicrobarEnhancement","","UI","ElvUI_MicrobarEnhancement-*.zip", true, 280)),
    ];
    public static IReadOnlyList<AddonSource> Sources { get; } = Entries.Select(x => x.Source).ToArray();
    public static IEnumerable<AddonSource> Since(int version) => Entries.Where(x => x.Version > version).Select(x => x.Source);
}
