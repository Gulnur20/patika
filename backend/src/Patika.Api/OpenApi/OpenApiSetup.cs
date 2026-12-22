using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Scalar.AspNetCore;

namespace Patika.Api.OpenApi;

/// <summary>
/// API dokümantasyonu: /openapi/v1.json (makine için) ve /docs (insan için, Scalar ile denenebilir sayfa).
/// Giriş gereken uçlar kilitli görünür; sayfadaki "Auth" kutusuna token yapıştırınca denenebilir.
/// Docs:Enabled=false ile kapatılabilir (varsayılan açık: portfolyoda göstermek için).
/// </summary>
public static class OpenApiSetup
{
    private const string BearerScheme = "Bearer";

    public static IServiceCollection AddPatikaOpenApi(this IServiceCollection services) =>
        services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info = new OpenApiInfo
                {
                    Title = "Patika API",
                    Version = "v1",
                    Description =
                        "Yürüyüş rotası uygulaması Patika'nın API'si. Giriş gereken uçlar için önce " +
                        "`POST /api/auth/login` ile token al, sonra sağ üstteki kimlik doğrulama kutusuna yapıştır.\n\n" +
                        "API of Patika, a hiking trail app. For locked endpoints, get a token from `POST /api/auth/login` first.",
                };
                document.Components ??= new OpenApiComponents();
                document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
                document.Components.SecuritySchemes[BearerScheme] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    BearerFormat = "JWT",
                    Description = "POST /api/auth/login cevabındaki token.",
                };
                return Task.CompletedTask;
            });

            // [RequireAuthorization] olan uçlara kilit işareti.
            options.AddOperationTransformer((operation, context, _) =>
            {
                var metadata = context.Description.ActionDescriptor.EndpointMetadata;
                if (metadata.OfType<IAuthorizeData>().Any() && !metadata.OfType<IAllowAnonymous>().Any())
                {
                    operation.Security ??= [];
                    operation.Security.Add(new OpenApiSecurityRequirement
                    {
                        [new OpenApiSecuritySchemeReference(BearerScheme, context.Document)] = []
                    });
                }
                return Task.CompletedTask;
            });
        });

    public static WebApplication MapPatikaDocs(this WebApplication app)
    {
        if (!app.Configuration.GetValue("Docs:Enabled", true)) return app;

        app.MapOpenApi();
        app.MapScalarApiReference("/docs", options => options
            .WithTitle("Patika API")
            .WithTheme(ScalarTheme.DeepSpace)
            .WithDefaultHttpClient(ScalarTarget.JavaScript, ScalarClient.Fetch)
            .AddPreferredSecuritySchemes(BearerScheme));
        return app;
    }
}
