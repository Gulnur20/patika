using Patika.Application.Common;

namespace Patika.Application.Trails;

/// <summary>
/// İsimle arama: /api/trails/search?q=karia&amp;lat=37.2&amp;lon=28.3
/// Konum verilirse eşit derecede eşleşen rotalardan yakın olan önce gelir ve uzaklık da yazılır.
/// </summary>
public sealed record TrailNameSearchQuery(
    string? Q,
    double? Latitude = null,
    double? Longitude = null,
    int Page = 1,
    int PageSize = 20)
{
    public const int MinLength = 2;
    public const int MaxLength = 60;

    public TrailNameSearchQuery Normalize() => this with
    {
        Q = Q?.Trim(),
        Page = Math.Max(1, Page),
        PageSize = Math.Clamp(PageSize, 1, TrailListQuery.MaxPageSize)
    };

    public bool HasLocation => Latitude is not null && Longitude is not null;
}

public static class TrailNameSearchQueryValidator
{
    public static Dictionary<string, string[]> Validate(TrailNameSearchQuery q)
    {
        var errors = new Dictionary<string, string[]>();

        var text = q.Q?.Trim() ?? "";
        if (text.Length < TrailNameSearchQuery.MinLength)
            errors["q"] = [Lang.Pick($"Aramak için en az {TrailNameSearchQuery.MinLength} harf yaz.", $"Type at least {TrailNameSearchQuery.MinLength} letters to search.")];
        else if (text.Length > TrailNameSearchQuery.MaxLength)
            errors["q"] = [Lang.Pick($"Arama en fazla {TrailNameSearchQuery.MaxLength} karakter olabilir.", $"A search can be at most {TrailNameSearchQuery.MaxLength} characters.")];

        // Konum isteğe bağlı, ama verildiyse ikisi birden ve geçerli olmalı.
        if ((q.Latitude is null) != (q.Longitude is null))
            errors["location"] = [Lang.Pick("Konum için lat ve lon birlikte verilmeli.", "lat and lon must be given together.")];
        else if (q.Latitude is < -90 or > 90 || q.Longitude is < -180 or > 180)
            errors["location"] = [Lang.Pick("Enlem -90..90, boylam -180..180 arasında olmalı.", "Latitude must be -90..90 and longitude -180..180.")];

        return errors;
    }
}
