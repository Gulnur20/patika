namespace Patika.Infrastructure.Email;

/// <summary>
/// "Email" ayarları. SmtpHost boşsa e-posta gönderilmez, sadece günlüğe yazılır (geliştirme).
/// Ücretsiz seçenekler: Brevo (günde 300), ya da Gmail "uygulama şifresi". Adımlar: docs/yayin.md.
/// </summary>
public sealed class EmailOptions
{
    public const string SectionName = "Email";

    public string? SmtpHost { get; set; }
    public int SmtpPort { get; set; } = 587;
    public string? SmtpUserName { get; set; }
    public string? SmtpPassword { get; set; }

    /// <summary>Gönderen adresi. SMTP sağlayıcısında doğrulanmış olmalı.</summary>
    public string? FromAddress { get; set; }
    public string FromName { get; set; } = "Patika";

    /// <summary>
    /// SMTP yokken e-postanın metnini (içindeki kodla birlikte) günlüğe yaz. SADECE geliştirmede açılır:
    /// yayında günlüğü okuyan herkes başkasının şifre sıfırlama kodunu görebilirdi.
    /// </summary>
    public bool LogBodiesWhenNotConfigured { get; set; }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(SmtpHost) && !string.IsNullOrWhiteSpace(FromAddress);
}
