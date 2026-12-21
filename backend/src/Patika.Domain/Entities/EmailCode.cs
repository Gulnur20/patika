namespace Patika.Domain.Entities;

public enum EmailCodePurpose
{
    /// <summary>"Bu e-posta gerçekten senin mi?"</summary>
    VerifyEmail = 1,

    /// <summary>Şifremi unuttum.</summary>
    ResetPassword = 2
}

/// <summary>
/// E-postayla gönderilen 6 haneli, tek kullanımlık kod. Kodun kendisi saklanmaz, sadece özeti:
/// veritabanı ele geçse de geçerli kodlar okunamasın. Kullanıcı başına amaç başına tek kod;
/// yenisi istenince eskisinin yerine geçer.
/// </summary>
public class EmailCode
{
    public Guid UserId { get; set; }
    public User? User { get; set; }

    public EmailCodePurpose Purpose { get; set; }

    public required string CodeHash { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }

    /// <summary>Yanlış deneme sayısı. Sınır dolunca kod geçersiz olur (6 hane tahminle bulunamasın).</summary>
    public int FailedAttempts { get; set; }
}
