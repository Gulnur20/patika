using NetTopologySuite.Geometries;

namespace Patika.Domain.Entities;

/// <summary>Yolun şu anki durumu: kalıcı bir yorum değil, birkaç gün ya da hafta sonra kendiliğinden kalkan uyarı.</summary>
public enum TrailConditionType
{
    Closed = 1,      // yol kapalı / geçilmiyor
    Muddy = 2,       // çamur
    FallenTree = 3,  // devrilmiş ağaç
    Overgrown = 4,   // bitki kaplamış, iz kaybolmuş
    Damaged = 5,     // köprü/yol hasarlı, heyelan
    SnowIce = 6,     // kar, buz
    NoWater = 7,     // su kaynağı kurumuş
    Other = 8        // diğer (not zorunlu)
}

/// <summary>
/// Bir kullanıcının bir rota için bildirdiği durum ("köprü yıkılmış", "çok çamurlu"). Süresi dolunca
/// listede görünmez. Kullanıcı başına rota başına her türden tek bildirim; tekrar bildirince tazelenir.
/// </summary>
public class TrailCondition
{
    public Guid Id { get; set; }

    public Guid TrailId { get; set; }
    public Trail? Trail { get; set; }

    public Guid UserId { get; set; }
    public User? User { get; set; }

    public TrailConditionType Type { get; set; }

    public string? Note { get; set; }

    /// <summary>Bildirenin o an bulunduğu yer (rotaya yakınsa). Haritada uyarı işareti olarak görünür.</summary>
    public Point? Location { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
}
