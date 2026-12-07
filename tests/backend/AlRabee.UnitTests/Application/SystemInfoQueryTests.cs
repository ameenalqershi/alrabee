using AlRabee.Application.SystemInfo;

namespace AlRabee.UnitTests.Application;

public sealed class SystemInfoQueryTests
{
    [Fact]
    public void Query_uses_configured_descriptor_and_injected_clock()
    {
        var time = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var query = new SystemInfoQuery(new ServiceDescriptor("Test API", "2"), new FixedClock(time));
        Assert.Equal(new ServiceInfo("Test API", "2", time), query.Execute());
    }

    [Fact]
    public void Query_normalizes_offset_to_utc()
    {
        var time = new DateTimeOffset(2026, 1, 1, 3, 0, 0, TimeSpan.FromHours(3));
        var query = new SystemInfoQuery(new ServiceDescriptor("Test API", "2"), new FixedClock(time));
        Assert.Equal(TimeSpan.Zero, query.Execute().UtcTime.Offset);
        Assert.Equal(time.ToUniversalTime(), query.Execute().UtcTime);
    }

    private sealed class FixedClock(DateTimeOffset value) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => value;
    }
}
