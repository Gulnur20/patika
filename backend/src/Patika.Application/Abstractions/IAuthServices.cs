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
    AccessToken CreateFor(User user);
}

public interface IUserRepository
{
    Task<bool> UserNameExistsAsync(string normalizedUserName, CancellationToken ct = default);
    Task<bool> EmailExistsAsync(string normalizedEmail, CancellationToken ct = default);

    /// <summary>Kullanıcı adı ya da e-postayla arar.</summary>
    Task<User?> FindByLoginAsync(string normalizedLogin, CancellationToken ct = default);

    Task<User?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<bool> ExistsAsync(Guid id, CancellationToken ct = default);
    Task AddAsync(User user, CancellationToken ct = default);

    /// <summary>Kullanıcıyı ve (veritabanındaki cascade ile) bütün rotalarını siler. Silindiyse true.</summary>
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);
}
