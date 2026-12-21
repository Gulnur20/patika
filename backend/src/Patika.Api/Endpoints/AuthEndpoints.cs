using Microsoft.AspNetCore.Mvc;
using Patika.Application.Auth;
using Patika.Application.Common;

namespace Patika.Api.Endpoints;

public static class AuthEndpoints
{
    /// <summary>Kayıt/giriş uç noktalarına dakikada sınırlı istek: şifre tahmin saldırılarını yavaşlatır.</summary>
    public const string RateLimitPolicy = "auth";

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").WithTags("Auth");

        group.MapPost("/register", async (RegisterRequest request, IAuthService auth, CancellationToken ct) =>
        {
            var errors = AuthValidator.Validate(request);
            if (errors.Count > 0)
                return Results.ValidationProblem(errors);

            var result = await auth.RegisterAsync(request, ct);
            return result.Response is { } response
                ? Results.Created("/api/auth/me", response)
                : Results.ValidationProblem(result.Conflicts!, statusCode: StatusCodes.Status409Conflict,
                    title: Lang.Pick("Bu bilgilerle zaten bir hesap var.", "An account with these details already exists."));
        })
        .RequireRateLimiting(RateLimitPolicy)
        .WithName("Register")
        .Produces<AuthResponse>(StatusCodes.Status201Created)
        .ProducesValidationProblem()
        .ProducesValidationProblem(StatusCodes.Status409Conflict);

        group.MapPost("/login", async (LoginRequest request, IAuthService auth, CancellationToken ct) =>
        {
            var errors = AuthValidator.Validate(request);
            if (errors.Count > 0)
                return Results.ValidationProblem(errors);

            return await auth.LoginAsync(request, ct) is { } response
                ? Results.Ok(response)
                : Results.Problem(
                    title: Lang.Pick("Kullanıcı adı/e-posta veya şifre hatalı.", "Wrong username/email or password."),
                    statusCode: StatusCodes.Status401Unauthorized);
        })
        .RequireRateLimiting(RateLimitPolicy)
        .WithName("Login")
        .Produces<AuthResponse>()
        .ProducesProblem(StatusCodes.Status401Unauthorized);

        // Uygulama açılınca "token hâlâ geçerli mi, ben kimim?" diye sorar.
        group.MapGet("/me", async (IAuthService auth, CancellationToken ct) =>
            await auth.GetMeAsync(ct) is { } me ? Results.Ok(me) : Results.Unauthorized())
        .RequireAuthorization()
        .WithName("Me")
        .Produces<UserResponse>()
        .Produces(StatusCodes.Status401Unauthorized);

        // Hesabı ve bütün rotaları kalıcı olarak siler (Google Play de bunu uygulama içinden ister).
        // Şifre sorulduğu için istek sınırı burada da var: şifre tahmini için kullanılamasın.
        group.MapDelete("/me", async ([FromBody] DeleteAccountRequest request, IAuthService auth, CancellationToken ct) =>
            await auth.DeleteMeAsync(request, ct) switch
            {
                DeleteAccountResult.Deleted => Results.NoContent(),
                DeleteAccountResult.WrongPassword => Results.ValidationProblem(
                    new Dictionary<string, string[]> { ["password"] = [Lang.Pick("Şifre hatalı.", "Wrong password.")] }),
                _ => Results.Unauthorized()
            })
        .RequireAuthorization()
        .RequireRateLimiting(RateLimitPolicy)
        .WithName("DeleteMe")
        .Produces(StatusCodes.Status204NoContent)
        .ProducesValidationProblem()
        .Produces(StatusCodes.Status401Unauthorized);

        return app;
    }
}
