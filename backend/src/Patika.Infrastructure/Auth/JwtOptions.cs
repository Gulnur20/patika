namespace Patika.Infrastructure.Auth;

/// <summary>appsettings.json'daki "Jwt" bölümü.</summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    /// <summary>Token'ı kim üretti (bu API).</summary>
    public string Issuer { get; set; } = "patika-api";

    /// <summary>Token kimin için (mobil uygulama).</summary>
    public string Audience { get; set; } = "patika-mobile";

    /// <summary>
    /// İmza anahtarı. Bunu bilen herkes sahte token üretebilir: gerçek sunucuda
    /// ortam değişkeninden (Jwt__SigningKey) verilir, ASLA repoya yazılmaz.
    /// </summary>
    public string SigningKey { get; set; } = "";

    /// <summary>Mobilde kullanıcıyı sık sık çıkış yaptırmamak için uzun tutuyoruz.</summary>
    public int ExpiresDays { get; set; } = 30;
}
