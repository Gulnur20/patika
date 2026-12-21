using Patika.Domain.Entities;

namespace Patika.Application.Abstractions;

/// <summary>Şifreyi geri çevrilemez şekilde özetler ve doğrular. Gerçek kodu Infrastructure'da.</summary>
public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string hash, string password);
}

public sealed record AccessToken(string Token, DateTime ExpiresAt);

/// <summary>Giriş yapan kullanıcıya JWT üretir.</summary>
public interface ITokenService
{
    /// <summary>Token'ın içine yazılan "kaçıncı şifre" numarasının adı (bkz. User.TokenVersion).</summary>
    public const string VersionClaim = "ver";

    AccessToken CreateFor(User user);
}

public interface IUserRepository
{
    Task<bool> UserNameExistsAsync(string normalizedUserName, CancellationToken ct = default);
    Task<bool> EmailExistsAsync(string normalizedEmail, CancellationToken ct = default);

    /// <summary>Kullanıcı adı ya da e-postayla arar.</summary>
    Task<User?> FindByLoginAsync(string normalizedLogin, CancellationToken ct = default);

    Task<User?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Her istekte token kontrolü için: kullanıcı yoksa null, varsa güncel TokenVersion.</summary>
    Task<int?> GetTokenVersionAsync(Guid id, CancellationToken ct = default);

    Task AddAsync(User user, CancellationToken ct = default);

    /// <summary>E-postayı doğrulanmış işaretler (zaten doğrulandıysa ilk tarih kalır).</summary>
    Task ConfirmEmailAsync(Guid id, DateTime confirmedAt, CancellationToken ct = default);

    /// <summary>
    /// Yeni şifreyi yazar, TokenVersion'ı bir artırır (eski oturumlar kapanır) ve e-postayı doğrulanmış
    /// sayar: kodu e-postadan okuyabildiyse adres onundur. Güncel kullanıcıyı döner.
    /// </summary>
    Task<User?> ResetPasswordAsync(Guid id, string passwordHash, DateTime confirmedAt, CancellationToken ct = default);

    /// <summary>Kullanıcıyı ve (veritabanındaki cascade ile) bütün rotalarını siler. Silindiyse true.</summary>
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);
}

/// <summary>Kullanıcı başına amaç başına tek kod saklar (bkz. EmailCode).</summary>
public interface IEmailCodeRepository
{
    Task<EmailCode?> GetAsync(Guid userId, EmailCodePurpose purpose, CancellationToken ct = default);

    /// <summary>Varsa eskisinin yerine yazar (aynı anda iki istek gelse de tek satır kalır).</summary>
    Task SaveAsync(EmailCode code, CancellationToken ct = default);

    Task IncrementFailedAttemptsAsync(Guid userId, EmailCodePurpose purpose, CancellationToken ct = default);

    /// <summary>Kodu siler. Silen bu çağrıysa true: aynı kod iki kez kullanılamasın.</summary>
    Task<bool> DeleteAsync(Guid userId, EmailCodePurpose purpose, CancellationToken ct = default);
}

public sealed record EmailMessage(string To, string Subject, string TextBody, string HtmlBody);

/// <summary>E-posta gönderir. Gerçek kodu Infrastructure'da (SMTP; ayar yoksa sadece günlüğe yazar).</summary>
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken ct = default);
}
