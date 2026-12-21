using NetTopologySuite.Geometries;
using Patika.Domain.Enums;

namespace Patika.Domain.Entities;

/// <summary>
/// Bir yürüyüş rotası. ("Route" adı ASP.NET'in [Route] özelliğiyle karıştığı için "Trail" = patika.)
/// </summary>
public class Trail
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }
    public User? User { get; set; }

    public required string Title { get; set; }
    public string? Description { get; set; }
    public Difficulty Difficulty { get; set; }

    // Bu değerleri kullanıcı girmiyor, sunucu noktalardan kendisi hesaplıyor (Adım 3).
    public double DistanceMeters { get; set; }
    public double ElevationGainMeters { get; set; }

    /// <summary>Gerçekte ne kadar sürdüğü. Saat bilgisi olmayan rotalarda (ör. OpenStreetMap) boş.</summary>
    public int? DurationSeconds { get; set; }

    /// <summary>Ortalama bir yürüyüşçünün ne kadar sürede bitireceği (Naismith kuralı).</summary>
    public int EstimatedMinutes { get; set; }

    /// <summary>Rotanın tamamı: art arda dizilmiş GPS noktaları (çizgi).</summary>
    public required LineString Path { get; set; }

    /// <summary>
    /// Noktalarda irtifa bilgisi var mı? Yoksa Path'teki Z değerleri anlamsız (0) ve
    /// haritaya gönderilmez. (PostGIS'te "bilinmiyor" anlamında NaN tutmak mesafe hesabını bozuyor.)
    /// </summary>
    public bool HasElevation { get; set; }

    /// <summary>
    /// Path'teki her noktanın kaydedildiği an (UTC), aynı sırayla. Sadece bütün noktaların saati
    /// biliniyorsa dolu (telefon kaydı, saatli GPX); OpenStreetMap rotalarında boş.
    /// Galeriden eklenen fotoğrafın yerini çekilme anından bulmak için kullanılır.
    /// </summary>
    public DateTime[]? PointTimes { get; set; }

    /// <summary>Başlangıç noktası. "Yakınımdaki rotalar" araması bunu kullanır.</summary>
    public required Point StartPoint { get; set; }

    public bool IsPublic { get; set; } = true;

    /// <summary>
    /// Haritada çizilmiş, henüz yürünmemiş rota. İstatistiklere ve ısı haritasına sayılmaz;
    /// "Rotayı takip et" ile yürünür, yürüyüş kaydı ayrı bir rota olur.
    /// </summary>
    public bool IsPlanned { get; set; }

    /// <summary>
    /// OpenStreetMap'ten aktarıldıysa oradaki rota (relation) numarası; kullanıcı kaydıysa boş.
    /// Aynı rotanın ikinci kez aktarılmasını engeller.
    /// </summary>
    public long? OsmId { get; set; }

    /// <summary>
    /// Uzun OSM parkurları (ör. 107 km'lik Karia Yolu bölümü) günlük etaplara bölünür: 1, 2, 3...
    /// Tek parça aktarılan rotalarda 1. Kullanıcı kayıtlarında boş.
    /// </summary>
    public int? OsmStage { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
