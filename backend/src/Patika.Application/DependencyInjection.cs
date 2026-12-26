using Microsoft.Extensions.DependencyInjection;
using Patika.Application.Auth;
using Patika.Application.Conditions;
using Patika.Application.Elevation;
using Patika.Application.Lists;
using Patika.Application.LongTrails;
using Patika.Application.Recommendations;
using Patika.Application.Notifications;
using Patika.Application.Osm;
using Patika.Application.Photos;
using Patika.Application.Points;
using Patika.Application.Reviews;
using Patika.Application.Trails;
using Patika.Application.Users;
using Patika.Application.Weather;

namespace Patika.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<ITrailService, TrailService>();
        services.AddScoped<ITrailPlanService, TrailPlanService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<EmailCodeService>();
        services.AddScoped<IOsmTrailImporter, OsmTrailImporter>();
        services.AddScoped<IElevationEnricher, ElevationEnricher>();
        services.AddScoped<ITrailPhotoService, TrailPhotoService>();
        services.AddScoped<ITrailWeatherService, TrailWeatherService>();
        services.AddScoped<ITrailReviewService, TrailReviewService>();
        services.AddScoped<ITrailConditionService, TrailConditionService>();
        services.AddScoped<IMapPointImporter, MapPointImporter>();
        services.AddScoped<ITrailPointService, TrailPointService>();
        services.AddScoped<ILongTrailService, LongTrailService>();
        services.AddScoped<INotifier, Notifier>();
        services.AddScoped<ITrailListService, TrailListService>();
        services.AddScoped<IRecommendationService, RecommendationService>();
        services.AddScoped<INotificationInboxService, NotificationInboxService>();
        services.AddScoped<IUserProfileService, UserProfileService>();
        return services;
    }
}
