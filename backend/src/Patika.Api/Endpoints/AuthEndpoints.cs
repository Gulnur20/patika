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

        // ─── E-posta doğrulama ──────────────────────────────────────────────────────
        // Kayıtta kod otomatik gönderilir; bu, "kodu tekrar gönder" içindir.
        group.MapPost("/verify-email/send", async (IAuthService auth, CancellationToken ct) =>
        {
            var result = await auth.SendVerificationCodeAsync(ct);
            return result.Status switch
            {
                SendCodeStatus.Sent or SendCodeStatus.AlreadyConfirmed => Results.NoContent(),
                SendCodeStatus.TooSoon => TooSoon(result.RetryAfterSeconds),
                SendCodeStatus.SendFailed => EmailFailed(),
                _ => Results.Unauthorized()
            };
        })
        .RequireAuthorization()
        .RequireRateLimiting(RateLimitPolicy)
        .WithName("SendVerificationCode")
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status429TooManyRequests)
        .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        group.MapPost("/verify-email", async (ConfirmEmailRequest request, IAuthService auth, CancellationToken ct) =>
            await auth.ConfirmEmailAsync(request, ct) is { } user ? Results.Ok(user) : WrongCode())
        .RequireAuthorization()
        .RequireRateLimiting(RateLimitPolicy)
        .WithName("ConfirmEmail")
        .Produces<UserResponse>()
        .ProducesValidationProblem();

        // ─── Şifremi unuttum ────────────────────────────────────────────────────────
        // Hesap olsun olmasın hep 204: bu formdan kimin kayıtlı olduğu öğrenilemesin.
        group.MapPost("/forgot-password", async (ForgotPasswordRequest request, IAuthService auth, CancellationToken ct) =>
        {
            var errors = AuthValidator.Validate(request);
            if (errors.Count > 0)
                return Results.ValidationProblem(errors);

            await auth.ForgotPasswordAsync(request, ct);
            return Results.NoContent();
        })
        .RequireRateLimiting(RateLimitPolicy)
        .WithName("ForgotPassword")
        .Produces(StatusCodes.Status204NoContent)
        .ProducesValidationProblem();

        // Kod doğruysa şifre değişir, diğer telefonlardaki oturumlar kapanır ve bu telefon giriş yapmış olur.
        group.MapPost("/reset-password", async (ResetPasswordRequest request, IAuthService auth, CancellationToken ct) =>
        {
            var errors = AuthValidator.Validate(request);
            if (errors.Count > 0)
                return Results.ValidationProblem(errors);

            return await auth.ResetPasswordAsync(request, ct) is { } response ? Results.Ok(response) : WrongCode();
        })
        .RequireRateLimiting(RateLimitPolicy)
        .WithName("ResetPassword")
        .Produces<AuthResponse>()
        .ProducesValidationProblem();

        return app;
    }

    private static IResult WrongCode() => Results.ValidationProblem(new Dictionary<string, string[]>
    {
        ["code"] = [Lang.Pick("Kod hatalı ya da süresi dolmuş. Yeni kod isteyebilirsin.", "The code is wrong or has expired. You can ask for a new one.")]
    });

    private static IResult TooSoon(int seconds) => Results.Problem(
        title: Lang.Pick($"Yeni kod için {seconds} saniye bekle.", $"Wait {seconds} seconds for a new code."),
        statusCode: StatusCodes.Status429TooManyRequests,
        extensions: new Dictionary<string, object?> { ["retryAfterSeconds"] = seconds });

    private static IResult EmailFailed() => Results.Problem(
        title: Lang.Pick("E-posta şu an gönderilemedi, biraz sonra tekrar dene.", "The email couldn't be sent right now, try again later."),
        statusCode: StatusCodes.Status503ServiceUnavailable);
}
