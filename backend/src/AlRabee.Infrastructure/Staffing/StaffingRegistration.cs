using AlRabee.Application.Staffing;
using Microsoft.Extensions.DependencyInjection;

namespace AlRabee.Infrastructure.Staffing;

public static class StaffingRegistration
{
    public static IServiceCollection AddStaffingRequests(this IServiceCollection services)
    {
        services.AddScoped<IStaffingRequests, EfStaffingRequests>();
        return services;
    }
}
