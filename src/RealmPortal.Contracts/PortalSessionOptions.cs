namespace RealmPortal.Contracts;

public sealed class PortalSessionOptions
{
    public int AdminIdleMinutes { get; set; } = 480;
    public int PlayerIdleMinutes { get; set; } = 1440;
    public int AbsoluteMinutes { get; set; } = 10080;
    public const int EnrollmentMinutes = 10;

    public TimeSpan Idle(bool admin) => TimeSpan.FromMinutes(admin ? AdminIdleMinutes : PlayerIdleMinutes);
    public void Validate()
    {
        if (AdminIdleMinutes is < 10 or > 10080 || PlayerIdleMinutes is < 10 or > 10080 ||
            AbsoluteMinutes < Math.Max(AdminIdleMinutes, PlayerIdleMinutes) || AbsoluteMinutes > 43200)
            throw new InvalidOperationException("Invalid portal session lifetime configuration.");
    }
}
