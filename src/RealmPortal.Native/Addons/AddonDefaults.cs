using RealmPortal.Contracts;
namespace RealmPortal.Native.Addons;
public static class AddonDefaults
{
    public static IReadOnlyList<AddonSource> Sources { get; } = [
        new("ae411a0e05833050357da66b71bdada3","GuildDKP-WOTLK","ElvUI_GuildDKP","","Raid","GuildDKP-WOTLK-*.zip", true, 0),
        new("14a3fddc980c09c51c92abfaee51fe98","GRM-WOTLK","ElvUI_GRM","","Utilities","GRM-WOTLK-*.zip", true, 10),
        new("10edee0ed49e5541c19e7443c18e30ac","GearLens-WOTLK","ElvUI_GearLens","","UI","GearLens-WOTLK-*.zip", true, 20),
        new("f4f64afde65cd8ee6ff1a3211440571d","CarboniteRevisited-WOTLK","ElvUI_CarboniteRevisited","","UI","CarboniteRevisited-WOTLK-*.zip", true, 30),
        new("1a979c6eacf1e83737f8bb1ddef9d91c","RoleUISync-WOTLK","RoleUISync","","UI","RoleUISync-WOTLK-*.zip", true, 40),
        new("934e9dc8ceac98a355249e1a88af072e","InspectData-WOTLK","ElvUI_InspectData","","UI","InspectData-WOTLK-*.zip", true, 50),
        new("d35532c8ac8475fe55082fc0d42b4c9e","PlayerAlias-WOTLK","ElvUI_PlayerAlias","","Utilities","PlayerAlias-WOTLK-*.zip", true, 60),
        new("65869012fbc8bd3ce3befa672bf4dca2","DeathRollMate-WOTLK","DeathRollMate","","Utilities","DeathRollMate-WOTLK-*.zip", true, 70),
        new("5717c7402dfacd91c951cfed100e4c43","RaidFails-WOTLK","Mortoizes_RaidFails","","Raid","RaidFails-WOTLK-*.zip", true, 80),
        new("f04be1891740b43ec42bc70a9fa6106e","RaidHelper-WOTLK","Mortoizes_RaidHelper","","Raid","RaidHelper-WOTLK-*.zip", true, 90),
        new("8e889742e84fe24e360c788d2fd0802f","AutoFlood-WOTLK","Mortoizes_AutoFlood","","Utilities","AutoFlood-WOTLK-*.zip", true, 100),
        new("acf7afadd8a24ff4ffda02c460e75f58","Auctions-WOTLK","Mortoizes_Auctions","","Utilities","Auctions-WOTLK-*.zip", true, 110),
        new("5802e7e8f2db5f9b95ab4f98d0ad1ae4","WhisperHelper-WOTLK","Mortoizes_WhisperHelper","","Utilities","WhisperHelper-WOTLK-*.zip", true, 120),
        new("89233e8491e1c467483985b4f53e0f6e","StabilityMonitor-WOTLK","MortoizeStabilityMonitor","","Utilities","StabilityMonitor-WOTLK-*.zip", true, 130),
        new("d151e00a0df54439602056ac8d2ec946","DataStore-WOTLK","DataStore-WOTLK","","Library","DataStore-WOTLK-*.zip", true, 140),
        new("95315aea24d096c469352f54cf0841a0","ElvUI","ElvUI","","UI","ElvUI-*.zip", true, 150),
        new("e353c5a7157be6e1e57551acc520c0be","Cell-WotLK","Cell-WotLK","","Raid","Cell-WotLK-*.zip", true, 160),
        new("e3cc9e64fe24d22423aedc5858b3f633","RaidCooldowns-WOTLK","Mortoizes_RaidCooldowns","","Raid","RaidCooldowns-WOTLK-*.zip", true, 170),
        new("69d508a0312745d1442354deb523e2af","WeakAuras-WotLK","WeakAuras-WotLK","","UI","WeakAuras-WotLK-*.zip", true, 180),
        new("e8bce1d2bce3b304cea62dd8afc850bd","DBM-Warmane","DBM-Warmane","","Raid","DBM-Warmane-*.zip", true, 190),
        new("d2125df623f748a52757f0e88dd5c1fb","ElvUI_AddOnSkins","ElvUI_AddOnSkins","","UI","ElvUI_AddOnSkins-*.zip", true, 200),
        new("94457d1fe1c9a46e45441b3e258051f0","ElvUI_ProjectZidras","ElvUI_ProjectZidras","","UI","ElvUI_ProjectZidras-*.zip", true, 210),
        new("b7526ef2b1964d4772b91f4d08811bda","WotLK-RSA","WotLK-RSA","","Combat","WotLK-RSA-*.zip", true, 220),
        new("3a776a11c8bf1c365613be0f95d175a4","LibGetFrame","LibGetFrame","","Library","LibGetFrame-*.zip", true, 230),
        new("fa3cdd674a736f126133cc75d6f9e43f","RealmTools-WOTLK","RealmTools-WOTLK","","Utilities","RealmTools-*.zip", true, 240),
    ];
}
