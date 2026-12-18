namespace Patika.Domain.Entities;

/// <summary>Kullanıcının "sonra yürürüm" diye kaydettiği rota. Bir kullanıcı bir rotayı en fazla bir kez kaydeder.</summary>
public class TrailFavorite
{
    public Guid UserId { get; set; }
    public User? User { get; set; }

    public Guid TrailId { get; set; }
    public Trail? Trail { get; set; }

    /// <summary>Favorilere eklendiği an: liste son eklenenden başlar.</summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
