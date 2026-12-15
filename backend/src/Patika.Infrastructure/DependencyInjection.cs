using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Patika.Application.Abstractions;
using Patika.Infrastructure.Persistence;
using Patika.Infrastructure.Repositories;

namespace Patika.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Patika")
            ?? throw new InvalidOperationException("'Patika' bağlantı cümlesi (connection string) bulunamadı.");

        services.AddDbContext<PatikaDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
                    {
                        // Point, LineString tiplerini PostGIS'e çevirir. geographyAsDefault: sorgudaki
                        // noktalar da "geography" sayılsın, böylece mesafeler derece değil METRE olur.
                        npgsql.UseNetTopologySuite(geographyAsDefault: true);
                        npgsql.MigrationsAssembly(typeof(PatikaDbContext).Assembly.FullName);
                    })
                   .UseSnakeCaseNamingConvention()); // UserName -> user_name (PostgreSQL geleneği)

        services.AddScoped<ITrailRepository, TrailRepository>();

        return services;
    }
}
