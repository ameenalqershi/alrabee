using AlRabee.Application.SystemInfo;
using AlRabee.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace AlRabee.UnitTests.Infrastructure;

public sealed class DependencyInjectionTests
{
    [Fact]
    public void Registration_resolves_scoped_query_and_singleton_clock()
    {
        var services = new ServiceCollection();
        services.AddSingleton(new ServiceDescriptor("Test", "1"));
        services.AddAlRabeeInfrastructure();
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        using var first = provider.CreateScope();
        using var second = provider.CreateScope();
        Assert.Same(first.ServiceProvider.GetRequiredService<TimeProvider>(), second.ServiceProvider.GetRequiredService<TimeProvider>());
        var query = first.ServiceProvider.GetRequiredService<ISystemInfoQuery>();
        Assert.Same(query, first.ServiceProvider.GetRequiredService<ISystemInfoQuery>());
        Assert.NotSame(query, second.ServiceProvider.GetRequiredService<ISystemInfoQuery>());
        Assert.Equal("Test", query.Execute().Name);
    }

    [Fact]
    public void Registration_preserves_existing_clock_and_is_idempotent()
    {
        var clock = new StubClock();
        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(clock);
        services.AddSingleton(new ServiceDescriptor("Test", "1"));
        services.AddAlRabeeInfrastructure().AddAlRabeeInfrastructure();
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        Assert.Same(clock, provider.GetRequiredService<TimeProvider>());
        Assert.Single(scope.ServiceProvider.GetServices<ISystemInfoQuery>());
    }

    [Fact]
    public void Registration_rejects_null_collection() =>
        Assert.Throws<ArgumentNullException>(() => DependencyInjection.AddAlRabeeInfrastructure(null!));

    private sealed class StubClock : TimeProvider { }
}
