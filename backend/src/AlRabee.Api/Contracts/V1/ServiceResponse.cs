using AlRabee.Application.SystemInfo;

namespace AlRabee.Api.Contracts.V1;

public sealed record ServiceResponse(string Name, string Version, DateTimeOffset UtcTime)
{
    public static ServiceResponse From(ServiceInfo info) => new(info.Name, info.Version, info.UtcTime);
}
