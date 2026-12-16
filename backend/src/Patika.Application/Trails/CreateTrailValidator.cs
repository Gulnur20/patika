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

        if (string.IsNullOrWhiteSpace(request.Title))
            errors["title"] = ["Rota adı boş olamaz."];
        else if (request.Title.Trim().Length > MaxTitleLength)
            errors["title"] = [$"Rota adı en fazla {MaxTitleLength} karakter olabilir."];

        if (request.Description is { Length: > MaxDescriptionLength })
            errors["description"] = [$"Açıklama en fazla {MaxDescriptionLength} karakter olabilir."];

        if (request.Difficulty is { } d && !Enum.IsDefined(d))
            errors["difficulty"] = ["Zorluk Easy, Moderate ya da Hard olmalı."];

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

    private static bool IsValid(TrackPointDto p) =>
        p is not null
        && p.Latitude is >= -90 and <= 90
        && p.Longitude is >= -180 and <= 180
        && (p.Elevation is null || (double.IsFinite(p.Elevation.Value) && p.Elevation is >= -500 and <= 9000));
}
