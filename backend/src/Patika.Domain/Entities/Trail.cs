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
    public int DurationSeconds { get; set; }

    /// <summary>Rotanın tamamı: art arda dizilmiş GPS noktaları (çizgi).</summary>
    public required LineString Path { get; set; }

    /// <summary>Başlangıç noktası. "Yakınımdaki rotalar" araması bunu kullanır.</summary>
    public required Point StartPoint { get; set; }

    public bool IsPublic { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
