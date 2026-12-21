using Patika.Application.Abstractions;
using Patika.Application.Common;
using Patika.Domain.Entities;

namespace Patika.Application.Auth;

/// <summary>Kayıt sonucu: ya giriş bilgisi ya da "bu ad alınmış" gibi çakışma hataları.</summary>
public sealed record RegisterResult(AuthResponse? Response, Dictionary<string, string[]>? Conflicts)
{
    public static RegisterResult Ok(AuthResponse r) => new(r, null);
    public static RegisterResult Conflict(Dictionary<string, string[]> c) => new(null, c);
}

public interface IAuthService
{
    Task<RegisterResult> RegisterAsync(RegisterRequest request, CancellationToken ct = default);

    /// <summary>Bilgiler yanlışsa null. Hangisinin yanlış olduğunu bilerek söylemiyoruz.</summary>
    Task<AuthResponse?> LoginAsync(LoginRequest request, CancellationToken ct = default);

    Task<UserResponse?> GetMeAsync(CancellationToken ct = default);

    /// <summary>Giriş yapmış kullanıcının hesabını ve bütün rotalarını kalıcı olarak siler.</summary>
    Task<DeleteAccountResult> DeleteMeAsync(DeleteAccountRequest request, CancellationToken ct = default);

    /// <summary>
    /// Uygulama olmadan (web sayfasından) hesap silme: kullanıcı adı/e-posta ve şifreyle. Kullanıcı yoksa da
    /// WrongPassword döner: hangi adların kayıtlı olduğu bu formdan öğrenilemesin.
    /// </summary>
    Task<DeleteAccountResult> DeleteWithCredentialsAsync(LoginRequest request, CancellationToken ct = default);
}

public enum DeleteAccountResult { Deleted, WrongPassword, NotFound }

public sealed class AuthService(
    IUserRepository users,
    IPasswordHasher hasher,
    ITokenService tokens,
    ICurrentUser currentUser) : IAuthService
{
    public async Task<RegisterResult> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
    {
        var userName = request.UserName.Trim();
        var email = request.Email.Trim();
        var normalizedUserName = User.Normalize(userName);
        var normalizedEmail = User.Normalize(email);

        var conflicts = new Dictionary<string, string[]>();
        if (await users.UserNameExistsAsync(normalizedUserName, ct))
            conflicts["userName"] = [Lang.Pick("Bu kullanıcı adı alınmış.", "This username is taken.")];
        if (await users.EmailExistsAsync(normalizedEmail, ct))
            conflicts["email"] = [Lang.Pick("Bu e-postayla zaten bir hesap var.", "An account with this email already exists.")];
        if (conflicts.Count > 0)
            return RegisterResult.Conflict(conflicts);

        var user = new User
        {
            Id = Guid.NewGuid(),
            UserName = userName,
            NormalizedUserName = normalizedUserName,
            Email = email,
            NormalizedEmail = normalizedEmail,
            PasswordHash = hasher.Hash(request.Password),
            CreatedAt = DateTime.UtcNow
        };
        await users.AddAsync(user, ct);

        return RegisterResult.Ok(CreateResponse(user));
    }

    public async Task<AuthResponse?> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var user = await users.FindByLoginAsync(User.Normalize(request.Login), ct);

        // Kullanıcı yoksa da, şifre yanlışsa da aynı cevap: saldırgan hangi kullanıcı
        // adlarının var olduğunu öğrenemesin.
        if (user is null || !hasher.Verify(user.PasswordHash, request.Password))
            return null;

        return CreateResponse(user);
    }

    public async Task<UserResponse?> GetMeAsync(CancellationToken ct = default) =>
        currentUser.UserId is { } id && await users.GetByIdAsync(id, ct) is { } user
            ? ToResponse(user)
            : null;

    public async Task<DeleteAccountResult> DeleteMeAsync(DeleteAccountRequest request, CancellationToken ct = default)
    {
        if (currentUser.UserId is not { } id || await users.GetByIdAsync(id, ct) is not { } user)
            return DeleteAccountResult.NotFound;

        if (!hasher.Verify(user.PasswordHash, request.Password ?? ""))
            return DeleteAccountResult.WrongPassword;

        return await users.DeleteAsync(id, ct) ? DeleteAccountResult.Deleted : DeleteAccountResult.NotFound;
    }

    public async Task<DeleteAccountResult> DeleteWithCredentialsAsync(LoginRequest request, CancellationToken ct = default)
    {
        var user = await users.FindByLoginAsync(User.Normalize(request.Login ?? ""), ct);
        if (user is null || !hasher.Verify(user.PasswordHash, request.Password ?? ""))
            return DeleteAccountResult.WrongPassword;

        return await users.DeleteAsync(user.Id, ct) ? DeleteAccountResult.Deleted : DeleteAccountResult.NotFound;
    }

    private AuthResponse CreateResponse(User user)
    {
        var token = tokens.CreateFor(user);
        return new AuthResponse(token.Token, token.ExpiresAt, ToResponse(user));
    }

    private static UserResponse ToResponse(User u) => new(u.Id, u.UserName, u.Email, u.CreatedAt);
}
