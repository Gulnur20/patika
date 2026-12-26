using Patika.Domain.Enums;

namespace Patika.Application.Trails;

/// <summary>Telefonun GPS'inden gelen tek bir nokta.</summary>
public sealed record TrackPointDto(
    double Latitude,
    double Longitude,
    double? Elevation = null,
    DateTimeOffset? Time = null);

/// <summary>POST /api/trails isteğinin gövdesi.</summary>
public sealed record CreateTrailRequest(
    string Title,
    string? Description,
    Difficulty? Difficulty,
    bool IsPublic,
    IReadOnlyList<TrackPointDto> Points);

/// <summary>Sunucunun noktalardan kendisi hesapladığı değerler.</summary>
public sealed record TrailMetrics(
    double DistanceMeters,
    double ElevationGainMeters,
    int? DurationSeconds,
    int EstimatedMinutes,
    Difficulty SuggestedDifficulty);

public sealed record TrailDetailsResponse(
    Guid Id,
    string Title,
    string? Description,
    Difficulty Difficulty,
    double DistanceMeters,
    double ElevationGainMeters,
    bool HasElevation, // false ise yokuş bilinmiyor (ör. OpenStreetMap rotası), 0 diye gösterme
    int? DurationSeconds,
    int EstimatedMinutes,
    double StartLatitude,
    double StartLongitude,
    int PointCount,
    bool IsPublic,
    string? OwnerUserName,
    DateTime CreatedAt,
    bool IsFavorite = false, // giriş yapan kullanıcı bu rotayı favorilerine eklemiş mi
    bool IsPlanned = false, // haritada çizilmiş, henüz yürünmemiş
    IReadOnlyList<string>? CompletedStages = null); // sadece yeni kaydedilen yürüyüşte: baştan sona geçtiği bilinen rotalar

/// <summary>PUT /api/trails/{id}: kullanıcının değiştirebildiği alanların hepsi (gönderilmeyen alan boşaltılır).</summary>
public sealed record UpdateTrailRequest(
    string Title,
    string? Description,
    Difficulty Difficulty,
    bool IsPublic);

/// <summary>Doğrulanmış ve temizlenmiş (Trim) değerler: veritabanına aynen yazılır.</summary>
public sealed record TrailDetailsUpdate(string Title, string? Description, Difficulty Difficulty, bool IsPublic);
