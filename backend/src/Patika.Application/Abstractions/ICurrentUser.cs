namespace Patika.Application.Abstractions;

/// <summary>İsteği gönderen kullanıcı (JWT'den okunur). Giriş yapılmamışsa UserId boştur.</summary>
public interface ICurrentUser
{
    Guid? UserId { get; }
}

public static class CurrentUserExtensions
{
    /// <summary>
    /// Giriş gerektiren işlemler için. Bu uç noktalar zaten [Authorize] ile korunduğundan
    /// buraya giriş yapılmadan gelinmesi bir programlama hatasıdır.
    /// </summary>
    public static Guid RequireUserId(this ICurrentUser user) =>
        user.UserId ?? throw new InvalidOperationException("Bu işlem giriş yapmış bir kullanıcı gerektirir.");
}
