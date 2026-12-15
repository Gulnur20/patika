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

    public TrailNearbyQuery Normalize() => this with
    {
        Page = Math.Max(1, Page),
        PageSize = Math.Clamp(PageSize, 1, TrailListQuery.MaxPageSize)
    };
}

public static class TrailNearbyQueryValidator
{
    public static Dictionary<string, string[]> Validate(TrailNearbyQuery q)
    {
        var errors = new Dictionary<string, string[]>();

        if (q.Latitude is null || q.Longitude is null)
            errors["location"] = ["Konum (lat ve lon) zorunlu."];
        else if (q.Latitude is < -90 or > 90 || q.Longitude is < -180 or > 180)
            errors["location"] = ["Enlem -90..90, boylam -180..180 arasında olmalı."];

        if (!(q.RadiusKm > 0 && q.RadiusKm <= TrailNearbyQuery.MaxRadiusKm))
            errors["radiusKm"] = [$"Arama yarıçapı 0 ile {TrailNearbyQuery.MaxRadiusKm} km arasında olmalı."];

        if (q.MinLengthKm is < 0)
            errors["minLengthKm"] = ["En kısa rota uzunluğu negatif olamaz."];

        if (q.MaxLengthKm is <= 0)
            errors["maxLengthKm"] = ["En uzun rota uzunluğu 0'dan büyük olmalı."];

        if (q.MinLengthKm is { } min && q.MaxLengthKm is { } max && min > max)
            errors["lengthKm"] = ["En kısa uzunluk, en uzundan büyük olamaz."];

        return errors;
    }
}
