using RealmPortal.Contracts;
using Xunit;
namespace RealmPortal.Native.Tests;
public sealed class SessionOptionsTests
{
    [Fact]public void SessionDefaultsAllowEightHourAdminAndTwentyFourHourPlayerIdle()
    {var options=new PortalSessionOptions();options.Validate();Assert.Equal(TimeSpan.FromHours(8),options.Idle(true));Assert.Equal(TimeSpan.FromHours(24),options.Idle(false));Assert.Equal(10080,options.AbsoluteMinutes);}
    [Theory]
    [InlineData(9,1440,10080)] [InlineData(480,10081,20000)] [InlineData(480,1440,1439)] [InlineData(480,1440,43201)]
    public void SessionConfigurationRejectsUnsafeLifetimes(int admin,int player,int absolute)
    {Assert.Throws<InvalidOperationException>(()=>new PortalSessionOptions{AdminIdleMinutes=admin,PlayerIdleMinutes=player,AbsoluteMinutes=absolute}.Validate());}
}
