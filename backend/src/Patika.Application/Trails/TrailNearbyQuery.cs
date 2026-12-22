using Patika.Application.Common;
using Patika.Domain.Enums;

namespace Patika.Application.Trails;

/// <summary>
/// "Konumuma 10 km içindeki, 3-7 km arası, kolay rotalar" araması.
/// </summary>
public sealed record TrailNearbyQuery(
    double? Latitude,
    double? Longitude,
    double RadiusKm = TrailNearbyQuery.DefaultRadiusKm,
    double? MinLengthKm = null,
    double? MaxLengthKm = null,
    IReadOnlyList<Difficulty>? Difficulties = null,
    int Page = 1,
    int PageSize = 20)
{
    public const double DefaultRadiusKm = 10;
    public const double MaxRadiusKm = 100;

    /// <summary>
    /// Harita tek seferde bu kadar işaret alabilir (listelerdeki 50'den fazla): telefon yakın olanları
    /// kümelediği için 200 işaret de okunur kalıyor. Sorgu sadece özet sütunları okuyor, yine hızlı.
    /// </summary>
    public const int MaxPageSize = 200;

    public TrailNearbyQuery Normalize() => this with
    {
        Page = Math.Max(1, Page),
        PageSize = Math.Clamp(PageSize, 1, MaxPageSize)
    };
}

public static class TrailNearbyQueryValidator
{
    public static Dictionary<string, string[]> Validate(TrailNearbyQuery q)
    {
        var errors = new Dictionary<string, string[]>();

        if (q.Latitude is null || q.Longitude is null)
            errors["location"] = [Lang.Pick("Konum (lat ve lon) zorunlu.", "Location (lat and lon) is required.")];
        else if (q.Latitude is < -90 or > 90 || q.Longitude is < -180 or > 180)
            errors["location"] = [Lang.Pick("Enlem -90..90, boylam -180..180 arasında olmalı.", "Latitude must be -90..90 and longitude -180..180.")];

        if (!(q.RadiusKm > 0 && q.RadiusKm <= TrailNearbyQuery.MaxRadiusKm))
            errors["radiusKm"] = [Lang.Pick($"Arama yarıçapı 0 ile {TrailNearbyQuery.MaxRadiusKm} km arasında olmalı.", $"Search radius must be between 0 and {TrailNearbyQuery.MaxRadiusKm} km.")];

        if (q.MinLengthKm is < 0)
            errors["minLengthKm"] = [Lang.Pick("En kısa rota uzunluğu negatif olamaz.", "Minimum length cannot be negative.")];

        if (q.MaxLengthKm is <= 0)
            errors["maxLengthKm"] = [Lang.Pick("En uzun rota uzunluğu 0'dan büyük olmalı.", "Maximum length must be greater than 0.")];

        if (q.MinLengthKm is { } min && q.MaxLengthKm is { } max && min > max)
            errors["lengthKm"] = [Lang.Pick("En kısa uzunluk, en uzundan büyük olamaz.", "Minimum length cannot exceed the maximum.")];

        return errors;
    }
}
