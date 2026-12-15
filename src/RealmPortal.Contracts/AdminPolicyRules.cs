namespace RealmPortal.Contracts;

public static class AdminPolicyRules
{
    public static void Validate(PortalPolicies? value)
    {
        var p = value ?? new();
        if (p.RewardTimeZone is null || p.RewardTimeZone.Length is < 1 or > 100 || !TimeZoneInfo.TryFindSystemTimeZoneById(p.RewardTimeZone, out _))
            throw new DemoException("Érvényes szervernap-időzóna szükséges.");
        if (p.DailyRewardAmount is < 1 or > 1000000) throw new DemoException("A napi jutalom 1 és 1000000 közötti egész SHARD lehet.");
        if (p.RewardResetHour is < 0 or > 23 || p.UnstuckCooldownMinutes is < 0 or > 10080 || p.ProfessionTargetSkill is not (75 or 150 or 225 or 300 or 375 or 450))
            throw new DemoException("Érvénytelen szolgáltatási szabály.");
    }
}
