using NetTopologySuite.Geometries;

namespace Patika.Domain.Entities;

/// <summary>
/// Bir rotaya eklenmiş fotoğrafın bilgileri. Resmin kendisi ayrı tabloda (<see cref="TrailPhotoImage"/>):
/// fotoğraf listesi okunurken megabaytlarca veri boşuna veritabanından gelmesin.
/// </summary>
public class TrailPhoto
{
    public Guid Id { get; set; }

    public Guid TrailId { get; set; }
    public Trail? Trail { get; set; }

    /// <summary>Fotoğrafı ekleyen: rotanın sahibi ya da rotayı yürüyen başka biri.</summary>
    public Guid UserId { get; set; }
    public User? User { get; set; }

    /// <summary>
    /// Çekildiği yer: fotoğrafın konum bilgisinden, o yoksa çekilme anında rotanın neresinde olunduğundan.
    /// Bilinmiyorsa ya da rotadan çok uzaksa boş.
    /// </summary>
    public Point? Location { get; set; }

    /// <summary>Çekildiği an. Bilinmiyorsa boş; sıralamada yüklenme anı kullanılır.</summary>
    public DateTime? TakenAt { get; set; }

    /// <summary>Sunucunun küçülttüğü resmin boyutları (piksel), dik çevrilmiş hâliyle.</summary>
    public int Width { get; set; }
    public int Height { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public TrailPhotoImage? Image { get; set; }
}

/// <summary>Fotoğrafın JPEG baytları: büyük hâli ve listelerde gösterilen küçük önizlemesi.</summary>
public class TrailPhotoImage
{
    public Guid PhotoId { get; set; }

    public required byte[] Full { get; set; }
    public required byte[] Thumbnail { get; set; }
}
