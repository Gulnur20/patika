using NetTopologySuite.Geometries;

namespace Patika.Application.Trails;

/// <summary>Aynı rotadaki bir yürüyüş: ne zaman ve ne kadar sürdü.</summary>
public sealed record RecordWalk(Guid TrailId, DateTime WalkedAt, int DurationSeconds);

/// <summary>
/// "Bu rotayı kaçıncı kez yürüdüm, geçen seferden hızlı mıyım?" Sadece kendi yürüyüşlerim karşılaştırılır.
/// </summary>
/// <param name="Attempts">Bu yürüyüş dahil, aynı rotadaki yürüyüş sayısı. 1 = ilk kez.</param>
/// <param name="Rank">Bu yürüyüşün süreye göre sırası (1 = en hızlı).</param>
/// <param name="Previous">Bundan önceki en son yürüyüş. İlk kezse null.</param>
/// <param name="Best">Diğerlerinin en hızlısı (bu yürüyüş hariç). İlk kezse null.</param>
public sealed record TrailRecordResponse(int Attempts, int Rank, RecordWalk? Previous, RecordWalk? Best)
{
    /// <summary>Daha önce de yürünmüş ve bu sefer hepsinden hızlı.</summary>
    public bool IsBest => Attempts > 1 && Rank == 1;
}

/// <summary>Veritabanından gelen aday: başlangıcı yakın, uzunluğu benzer, süresi bilinen kendi yürüyüşüm.</summary>
public sealed record RouteCandidate(Guid TrailId, LineString Path, double DistanceMeters, int DurationSeconds, DateTime WalkedAt);

/// <summary>
/// İki yürüyüş "aynı rota" mı? Başı ve sonu yakın, uzunlukları benzer ve çizgileri üst üste: birinin her
/// yerinden diğerine en fazla ~100 m (GPS sapması ve patikanın iki yanı). Kısa bir kısmı ortak olan
/// (aynı yerden başlayıp başka yere giden) yürüyüşler eşleşmez.
/// </summary>
public static class RouteMatcher
{
    public const double EndpointToleranceMeters = 150;
    public const double PathToleranceMeters = 100;

    /// <summary>Uzunluk farkı en fazla %15: aynı yolda GPS titremesi ve küçük sapmalar bu kadar fark yaratır.</summary>
    public const double LengthTolerance = 0.15;

    /// <summary>Her çizgiden bu kadar nokta diğerine yakın mı diye sorulur.</summary>
    public const int Samples = 25;

    public static bool IsSameRoute(LineString a, double aLength, LineString b, double bLength)
    {
        if (a.NumPoints < 2 || b.NumPoints < 2) return false;
        if (Math.Abs(aLength - bLength) > LengthTolerance * Math.Max(aLength, bLength)) return false;
        if (Meters(a.StartPoint.Coordinate, b.StartPoint.Coordinate) > EndpointToleranceMeters) return false;
        if (Meters(a.EndPoint.Coordinate, b.EndPoint.Coordinate) > EndpointToleranceMeters) return false;
        return Follows(a, b) && Follows(b, a); // iki yönde: biri diğerinin sadece bir parçası olmasın
    }

    /// <summary>"from" çizgisinin örnek noktalarının hepsi "to" çizgisine yakın mı?</summary>
    private static bool Follows(LineString from, LineString to)
    {
        var coords = from.Coordinates;
        var line = to.Coordinates;
        for (var k = 0; k < Samples; k++)
        {
            var p = coords[(int)Math.Round((double)k * (coords.Length - 1) / (Samples - 1))];
            if (DistanceToLine(p, line) > PathToleranceMeters) return false;
        }
        return true;
    }

    /// <summary>
    /// Noktanın çizgiye en kısa mesafesi. Noktanın çevresinde düzlem yaklaşımı (birkaç km'de hata binde birin altında):
    /// enlem-boylam farkı metreye çevrilir, her parçaya dik uzaklık bulunur.
    /// </summary>
    private static double DistanceToLine(Coordinate p, Coordinate[] line)
    {
        var metersPerLon = 111_320 * Math.Cos(p.Y * Math.PI / 180);
        const double metersPerLat = 110_540;
        var best = double.MaxValue;
        for (var i = 1; i < line.Length; i++)
        {
            var (ax, ay) = ((line[i - 1].X - p.X) * metersPerLon, (line[i - 1].Y - p.Y) * metersPerLat);
            var (bx, by) = ((line[i].X - p.X) * metersPerLon, (line[i].Y - p.Y) * metersPerLat);
            var (dx, dy) = (bx - ax, by - ay);
            var lengthSq = dx * dx + dy * dy;
            // Parçanın üstünde (0..1) noktaya en yakın yer; nokta orijinde.
            var t = lengthSq == 0 ? 0 : Math.Clamp(-(ax * dx + ay * dy) / lengthSq, 0, 1);
            var (x, y) = (ax + t * dx, ay + t * dy);
            best = Math.Min(best, Math.Sqrt(x * x + y * y));
            if (best == 0) break;
        }
        return best;
    }

    private static double Meters(Coordinate a, Coordinate b) =>
        TrailMetricsCalculator.HaversineMeters(new TrackPointDto(a.Y, a.X), new TrackPointDto(b.Y, b.X));
}

public static class TrailRecordBuilder
{
    /// <summary>Bu yürüyüş ve aynı rotadaki diğer yürüyüşlerimden sonucu çıkarır.</summary>
    public static TrailRecordResponse Build(RecordWalk current, IReadOnlyList<RecordWalk> others)
    {
        var all = others.Append(current).OrderBy(w => w.DurationSeconds).ThenBy(w => w.WalkedAt).ToList();
        var previous = others.Where(w => w.WalkedAt < current.WalkedAt).MaxBy(w => w.WalkedAt);
        var best = others.OrderBy(w => w.DurationSeconds).ThenBy(w => w.WalkedAt).FirstOrDefault();
        return new TrailRecordResponse(all.Count, all.IndexOf(current) + 1, previous, best);
    }
}
