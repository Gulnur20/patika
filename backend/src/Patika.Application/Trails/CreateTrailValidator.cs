using Patika.Domain.Enums;

namespace Patika.Application.Trails;

/// <summary>
/// Telefondan gelen isteği veritabanına dokunmadan önce kontrol eder.
/// Hata yoksa boş sözlük döner; varsa "alan adı → hata mesajları".
/// </summary>
public static class CreateTrailValidator
{
    public const int MinPoints = 2;
    public const int MaxPoints = 50_000; // saniyede 1 noktayla ~14 saatlik yürüyüş
    public const int MaxTitleLength = 120;
    public const int MaxDescriptionLength = 2000;

    public static Dictionary<string, string[]> Validate(CreateTrailRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        ValidateDetails(errors, request.Title, request.Description, request.Difficulty);

        var points = request.Points ?? [];
        if (points.Count < MinPoints)
        {
            errors["points"] = [$"Rota en az {MinPoints} noktadan oluşmalı."];
        }
        else if (points.Count > MaxPoints)
        {
            errors["points"] = [$"Rota en fazla {MaxPoints} nokta içerebilir."];
        }
        else
        {
            for (var i = 0; i < points.Count; i++)
            {
                if (IsValid(points[i])) continue;

                errors["points"] = [$"{i}. nokta geçersiz: enlem -90..90, boylam -180..180, irtifa -500..9000 m olmalı."];
                break;
            }
        }

        return errors;
    }

    /// <summary>Düzenleme isteği: kayıttakiyle aynı ad/açıklama kuralları, ama zorluk zorunlu.</summary>
    public static Dictionary<string, string[]> ValidateUpdate(UpdateTrailRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        ValidateDetails(errors, request.Title, request.Description, request.Difficulty);
        return errors;
    }

    /// <summary>Kayıtta ve düzenlemede ortak kurallar: aynı rota iki yoldan farklı kurallarla girilemesin.</summary>
    private static void ValidateDetails(Dictionary<string, string[]> errors, string? title, string? description, Difficulty? difficulty)
    {
        if (string.IsNullOrWhiteSpace(title))
            errors["title"] = ["Rota adı boş olamaz."];
        else if (title.Trim().Length > MaxTitleLength)
            errors["title"] = [$"Rota adı en fazla {MaxTitleLength} karakter olabilir."];

        if (description is { Length: > MaxDescriptionLength })
            errors["description"] = [$"Açıklama en fazla {MaxDescriptionLength} karakter olabilir."];

        // JSON'da zorluk hiç yoksa ya da 7 gibi bir sayıysa enum tanımsız değer alır.
        if (difficulty is { } d && !Enum.IsDefined(d))
            errors["difficulty"] = ["Zorluk Easy, Moderate ya da Hard olmalı."];
    }

    private static bool IsValid(TrackPointDto p) =>
        p is not null
        && p.Latitude is >= -90 and <= 90
        && p.Longitude is >= -180 and <= 180
        && (p.Elevation is null || (double.IsFinite(p.Elevation.Value) && p.Elevation is >= -500 and <= 9000));
}
