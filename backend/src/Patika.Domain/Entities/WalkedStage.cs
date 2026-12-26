namespace Patika.Domain.Entities;

/// <summary>
/// "Bu etabı yürüdüm" işareti: uzun parkurların ilerlemesi ("27 etabın 3'ü") bundan hesaplanır.
/// Yürüyüş kaydedilince kendiliğinden ya da elle konur. Bir kullanıcı bir rotayı en fazla bir kez işaretler.
/// </summary>
public class WalkedStage
{
    public Guid UserId { get; set; }
    public User? User { get; set; }

    public Guid TrailId { get; set; }
    public Trail? Trail { get; set; }

    /// <summary>Yürüyüşün tarihi; elle işaretlendiyse işaretleme anı.</summary>
    public DateTime WalkedAt { get; set; }
}
