namespace Patika.Domain.Entities;

public class User
{
    public Guid Id { get; set; }

    /// <summary>Kullanıcının yazdığı haliyle, ör. "Gulnur".</summary>
    public required string UserName { get; set; }

    /// <summary>Karşılaştırma için büyük harfli hali, ör. "GULNUR". "gulnur" ile "Gulnur" aynı kişi sayılsın.</summary>
    public required string NormalizedUserName { get; set; }

    public required string Email { get; set; }
    public required string NormalizedEmail { get; set; }

    /// <summary>Şifrenin kendisi ASLA saklanmaz; sadece geri çevrilemez özeti (PBKDF2).</summary>
    public required string PasswordHash { get; set; }

    /// <summary>E-postaya gönderilen kod girildiyse o an; doğrulanmadıysa null.</summary>
    public DateTime? EmailConfirmedAt { get; set; }

    /// <summary>
    /// Şifre değişince 1 artar. Token'ların içinde de yazar: numarası eski olan token reddedilir,
    /// böylece şifre sıfırlanınca bütün telefonlardaki eski oturumlar kapanır.
    /// </summary>
    public int TokenVersion { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<Trail> Trails { get; set; } = [];

    public static string Normalize(string value) => value.Trim().ToUpperInvariant();
}
