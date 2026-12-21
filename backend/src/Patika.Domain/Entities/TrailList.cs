namespace Patika.Domain.Entities;

/// <summary>
/// Kullanıcının kendi rota koleksiyonu: "Muğla'da şelaleli rotalar", "Kışın yürünecekler".
/// Herkese açıksa profilinde görünür. Kendi rotalarının yanında başkalarının herkese açık rotaları da eklenebilir.
/// </summary>
public class TrailList
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }
    public User? User { get; set; }

    public required string Title { get; set; }
    public string? Description { get; set; }
    public bool IsPublic { get; set; }

    public DateTime CreatedAt { get; set; }

    /// <summary>Son değişiklik (ad ya da rota eklenip çıkarılması): "son güncellenen önce" sıralaması.</summary>
    public DateTime UpdatedAt { get; set; }

    public List<TrailListItem> Items { get; set; } = [];
}

public class TrailListItem
{
    public Guid ListId { get; set; }
    public TrailList? List { get; set; }

    public Guid TrailId { get; set; }
    public Trail? Trail { get; set; }

    public DateTime AddedAt { get; set; }
}
