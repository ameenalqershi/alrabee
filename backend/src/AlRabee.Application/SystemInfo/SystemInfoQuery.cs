namespace AlRabee.Application.SystemInfo;

public sealed class SystemInfoQuery(ServiceDescriptor descriptor, TimeProvider clock) : ISystemInfoQuery
{
    public ServiceInfo Execute() => new(descriptor.Name, descriptor.Version, clock.GetUtcNow().ToUniversalTime());
}
