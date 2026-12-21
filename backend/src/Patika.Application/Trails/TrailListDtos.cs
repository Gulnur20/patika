using Patika.Domain.Enums;

namespace Patika.Application.Trails;

/// <summary>Listelerde gösterilen kısa rota bilgisi. Haritadaki çizgi (yüzlerce nokta) burada YOK, liste hafif kalsın.</summary>
public sealed record TrailSummaryResponse(
    Guid Id,
    string Title,
    Difficulty Difficulty,
    double DistanceMeters,
    double ElevationGainMeters,
    bool HasElevation, // false ise yokuş bilinmiyor (ör. OpenStreetMap rotası), 0 diye gösterme
    int EstimatedMinutes,
    int? DurationSeconds, // gerçek süre; saat bilgisi olmayan rotalarda boş
    double StartLatitude,
    double StartLongitude,
    bool IsPublic,
    string? OwnerUserName,
    DateTime CreatedAt,
    double? DistanceFromYouMeters = null, // sadece "yakınımdakiler" aramasında dolu
    bool IsPlanned = false); // haritada çizilmiş, henüz yürünmemiş

/// <summary>Sayfalı liste: "1. sayfa, 20'şer, toplam 134 rota".</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);
}

/// <summary>Listeleme isteği. Adım 5'te buraya konum ve mesafe filtreleri eklenecek.</summary>
/// <param name="Planned">Sadece "benim rotalarım"da: true = sadece planlananlar, false = sadece yürüdüklerim, null = hepsi.</param>
public sealed record TrailListQuery(int Page = 1, int PageSize = 20, bool? Planned = null)
{
    public const int MaxPageSize = 50;

    /// <summary>Saçma değerleri (sayfa 0, sayfa boyutu 10.000) makul sınırlara çeker.</summary>
    public TrailListQuery Normalize() => this with
    {
        Page = Math.Max(1, Page),
        PageSize = Math.Clamp(PageSize, 1, MaxPageSize)
    };
}
