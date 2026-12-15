using Microsoft.Extensions.DependencyInjection;
using Patika.Application.Trails;

namespace Patika.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<ITrailService, TrailService>();
        return services;
    }
}
