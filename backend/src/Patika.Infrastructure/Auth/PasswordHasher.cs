using Microsoft.AspNetCore.Identity;
using Patika.Domain.Entities;
using IPasswordHasher = Patika.Application.Abstractions.IPasswordHasher;

namespace Patika.Infrastructure.Auth;

/// <summary>
/// ASP.NET Core Identity'nin şifre özetleyicisi: PBKDF2 + HMAC-SHA512, rastgele tuz (salt),
/// 100.000 tur. Aynı şifre her seferinde farklı özet üretir; özetten şifre geri bulunamaz.
/// Şifreleme algoritmasını kendimiz yazmıyoruz: güvenlikte hazır, denenmiş kod kullanılır.
/// </summary>
public sealed class PasswordHasher : IPasswordHasher
{
    private readonly PasswordHasher<User> _inner = new();

    public string Hash(string password) => _inner.HashPassword(null!, password);

    public bool Verify(string hash, string password) =>
        _inner.VerifyHashedPassword(null!, hash, password) != PasswordVerificationResult.Failed;
}
