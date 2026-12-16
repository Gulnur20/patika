using Microsoft.Extensions.DependencyInjection;
using Patika.Application.Auth;
using Patika.Application.Elevation;
using Patika.Application.Osm;
using Patika.Application.Photos;
using Patika.Application.Trails;

namespace Patika.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<ITrailService, TrailService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IOsmTrailImporter, OsmTrailImporter>();
        services.AddScoped<IElevationEnricher, ElevationEnricher>();
        services.AddScoped<ITrailPhotoService, TrailPhotoService>();
        return services;
    }
}
