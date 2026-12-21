namespace Patika.Domain.Entities;

public enum NotificationType
{
    /// <summary>Rotama yorum yazıldı.</summary>
    Review = 1,

    /// <summary>Rotama fotoğraf eklendi.</summary>
    Photo = 2,

    /// <summary>Rotamda ya da favori rotamda yol durumu bildirildi.</summary>
    Condition = 3
}

/// <summary>
/// Uygulama içi bildirim ("ayse rotana 4 yıldız verdi"). Metin saklanmaz, sadece ne olduğu:
/// telefon kendi dilinde yazar; rota adı değişse de bildirim güncel adı gösterir.
/// </summary>
public class Notification
{
    public Guid Id { get; set; }

    /// <summary>Bildirimi alan.</summary>
    public Guid UserId { get; set; }
    public User? User { get; set; }

    public NotificationType Type { get; set; }

    public Guid TrailId { get; set; }
    public Trail? Trail { get; set; }

    /// <summary>Bunu yapan kişi.</summary>
    public Guid ActorId { get; set; }
    public User? Actor { get; set; }

    /// <summary>Yorumdaki yıldız (Review).</summary>
    public int? Rating { get; set; }

    /// <summary>Bildirilen durum (Condition).</summary>
    public TrailConditionType? ConditionType { get; set; }

    /// <summary>Aynı kişi okunmadan art arda fotoğraf eklerse tek bildirimde toplanır: "3 fotoğraf ekledi".</summary>
    public int Count { get; set; } = 1;

    public DateTime CreatedAt { get; set; }

    /// <summary>Okunduysa o an; okunmadıysa null.</summary>
    public DateTime? ReadAt { get; set; }
}

/// <summary>
/// Telefona anlık bildirim (push) göndermek için Expo'nun verdiği adres. Bir kullanıcının birden fazla
/// telefonu olabilir. Dil, bildirim metni o telefonun dilinde yazılsın diye kayıt anında saklanır.
/// </summary>
public class PushToken
{
    public required string Token { get; set; }

    public Guid UserId { get; set; }
    public User? User { get; set; }

    /// <summary>"tr" ya da "en".</summary>
    public required string Language { get; set; }

    public DateTime UpdatedAt { get; set; }
}
