using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Patika.Application.Abstractions;
using Patika.Application.Osm;
using Patika.Infrastructure.Auth;
using Patika.Infrastructure.Osm;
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

        services.AddScoped<TrailRepository>();
        services.AddScoped<ITrailRepository>(sp => sp.GetRequiredService<TrailRepository>());
        services.AddScoped<IOsmTrailStore>(sp => sp.GetRequiredService<TrailRepository>());

        // OpenStreetMap rotalarını Overpass API'den çeken istemci.
        services.Configure<OsmOptions>(configuration.GetSection(OsmOptions.SectionName));
        services.AddHttpClient<IOsmRouteSource, OverpassClient>(http =>
        {
            // Overpass kuralı: istemci kendini tanıtmalı. Kişisel bilgi yok, sadece uygulamanın adı.
            http.DefaultRequestHeaders.UserAgent.ParseAdd("Patika-hiking-route-importer/1.0");
            http.Timeout = TimeSpan.FromMinutes(4); // sorgunun sunucu tarafı sınırı 180 sn
        });
        services.AddScoped<IUserRepository, UserRepository>();

        // Giriş: şifre özetleme ve JWT üretimi.
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .Validate(o => o.SigningKey.Length >= 32, "Jwt:SigningKey en az 32 karakter olmalı.")
            .ValidateOnStart(); // anahtar unutulduysa uygulama hiç açılmasın, sonra şaşırmayalım
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddSingleton<ITokenService, JwtTokenService>();

        return services;
    }
}
