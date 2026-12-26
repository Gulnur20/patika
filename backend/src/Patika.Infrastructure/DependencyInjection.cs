using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Patika.Application.Abstractions;
using Patika.Application.Elevation;
using Patika.Application.LongTrails;
using Patika.Application.Osm;
using Patika.Application.Points;
using Patika.Infrastructure.Auth;
using Patika.Infrastructure.Elevation;
using Patika.Infrastructure.Email;
using Patika.Infrastructure.Notifications;
using Patika.Infrastructure.Images;
using Patika.Infrastructure.Osm;
using Patika.Infrastructure.Persistence;
using Patika.Infrastructure.Repositories;
using Patika.Application.Users;
using Patika.Application.Weather;
using Patika.Infrastructure.Weather;

namespace Patika.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = WithSearchSettings(PostgresConnectionString.Normalize(configuration.GetConnectionString("Patika")
            ?? throw new InvalidOperationException("'Patika' bağlantı cümlesi (connection string) bulunamadı.")));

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
        services.AddScoped<IElevationStore>(sp => sp.GetRequiredService<TrailRepository>());

        // OpenStreetMap rotalarını ve su/mola noktalarını Overpass API'den çeken istemci.
        services.Configure<OsmOptions>(configuration.GetSection(OsmOptions.SectionName));
        services.AddHttpClient<IOsmRouteSource, OverpassClient>(ConfigureOverpass);
        services.AddHttpClient<IOsmPointSource, OverpassClient>(ConfigureOverpass);
        services.AddScoped<IMapPointRepository, MapPointRepository>();
        services.AddScoped<ILongTrailRepository, LongTrailRepository>();

        // OSM rotalarına irtifa ekleyen yükseklik servisi (OpenTopoData, SRTM 30 m).
        services.Configure<ElevationOptions>(configuration.GetSection(ElevationOptions.SectionName));
        services.AddHttpClient<IElevationSource, OpenTopoDataClient>(http =>
        {
            http.DefaultRequestHeaders.UserAgent.ParseAdd("Patika-elevation/1.0");
            http.Timeout = TimeSpan.FromSeconds(60);
        });
        // Rota kartındaki hava durumu (Open-Meteo, anahtarsız). Sonuçlar bellekte 30 dk saklanır.
        services.AddMemoryCache();
        services.AddHttpClient<IWeatherProvider, OpenMeteoClient>(http =>
        {
            http.DefaultRequestHeaders.UserAgent.ParseAdd("Patika-weather/1.0");
            http.Timeout = TimeSpan.FromSeconds(10); // gelmezse kart havasız açılır, beklemeye değmez
        });
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IEmailCodeRepository, EmailCodeRepository>();

        // E-posta: SMTP ayarlıysa gerçekten gönderilir, değilse sadece günlüğe yazılır.
        var emailSection = configuration.GetSection(EmailOptions.SectionName);
        services.Configure<EmailOptions>(emailSection);
        if (emailSection.Get<EmailOptions>()?.IsConfigured == true)
            services.AddSingleton<IEmailSender, SmtpEmailSender>();
        else
            services.AddSingleton<IEmailSender, LogEmailSender>();

        // Rota fotoğrafları: veritabanında saklanır, yüklenirken SkiaSharp ile küçültülür.
        services.AddScoped<ITrailPhotoRepository, TrailPhotoRepository>();
        services.AddScoped<ITrailReviewRepository, TrailReviewRepository>();
        services.AddScoped<ITrailConditionRepository, TrailConditionRepository>();

        // Bildirimler: kutu veritabanında; telefona anlık bildirim (push) arka planda Expo üzerinden.
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<ITrailListRepository, TrailListRepository>();
        services.AddScoped<IRecommendationRepository, RecommendationRepository>();
        services.Configure<PushOptions>(configuration.GetSection(PushOptions.SectionName));
        services.AddHttpClient<IPushSender, ExpoPushSender>(http => http.Timeout = TimeSpan.FromSeconds(15));
        services.AddSingleton<PushQueue>();
        services.AddSingleton<IPushQueue>(sp => sp.GetRequiredService<PushQueue>());
        services.AddHostedService<PushDispatcher>();
        services.AddScoped<IUserProfileRepository, UserProfileRepository>();
        services.AddSingleton<IImageProcessor, SkiaImageProcessor>();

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

    private static void ConfigureOverpass(HttpClient http)
    {
        // Overpass kuralı: istemci kendini tanıtmalı. Kişisel bilgi yok, sadece uygulamanın adı.
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Patika-hiking-route-importer/1.0");
        http.Timeout = TimeSpan.FromMinutes(4); // sorgunun sunucu tarafı sınırı 180 sn
    }

    /// <summary>
    /// İsimle aramada "benzer kelime" eşiği. PostgreSQL'in varsayılanı 0.6; kısa kelimelerde tek harflik
    /// hatayı kaçırıyor ("karya" → "Karia" tam 0.5). 0.5'te farklı kelimeler ("likya") hâlâ eşleşmiyor.
    /// </summary>
    public const double WordSimilarityThreshold = 0.5;

    /// <summary>Her bağlantı açılırken pg_trgm eşiğini ayarlar (bağlantı havuzundaki her bağlantıda geçerli).</summary>
    private static string WithSearchSettings(string connectionString)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        var threshold = WordSimilarityThreshold.ToString(System.Globalization.CultureInfo.InvariantCulture);
        builder.Options = $"{builder.Options} -c pg_trgm.word_similarity_threshold={threshold}".Trim();
        return builder.ConnectionString;
    }
}
