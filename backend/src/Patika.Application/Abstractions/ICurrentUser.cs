namespace Patika.Application.Abstractions;

/// <summary>
/// İsteği gönderen kullanıcı. Şimdilik sabit bir demo kullanıcı;
/// Adım 9'da (JWT ile giriş) gerçek kullanıcıyı döndürecek.
/// </summary>
public interface ICurrentUser
{
    Guid UserId { get; }
}
