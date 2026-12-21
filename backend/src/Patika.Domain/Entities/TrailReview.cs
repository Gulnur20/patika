namespace Patika.Domain.Entities;

/// <summary>
/// Bir kullanıcının bir rota hakkındaki yorumu: 1-5 yıldız ve isteğe bağlı metin ("köprü yıkılmış",
/// "işaretler yeni boyanmış"). Kullanıcı başına rota başına tek yorum; tekrar yazınca güncellenir.
/// </summary>
public class TrailReview
{
    public Guid Id { get; set; }

    public Guid TrailId { get; set; }
    public Trail? Trail { get; set; }

    public Guid UserId { get; set; }
    public User? User { get; set; }

    /// <summary>1 (hiç beğenmedim) – 5 (harika).</summary>
    public int Rating { get; set; }

    public string? Text { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Son düzenleme. Liste buna göre sıralanır: patikanın güncel durumu önce görünsün.</summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
