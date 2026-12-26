using NetTopologySuite.Geometries;
using Patika.Application.Common;
using Patika.Application.Trails;
using Patika.Domain.Entities;
using Patika.Domain.Enums;

namespace Patika.Application.Osm;

/// <summary>
/// OSM rotasını uygulamanın Trail'lerine çevirir. Gerçek OSM verisi dağınıktır:
/// parçalar karışık sırada/yönde olabilir, aralarında boşluk olabilir ve Türkiye'deki rotaların
/// çoğu yüzlerce km'lik çok günlük parkurdur (Likya, Karia, Evliya Çelebi yolları).
/// Bu yüzden: (1) parçaları uç uca zincirle, (2) küçük boşlukları köprüle, (3) uzun bölümleri
/// günlük etaplara böl. Her etap ayrı bir rota olur ve kendi başlangıç noktasıyla aranabilir.
/// </summary>
public static class OsmTrailMapper
{
    /// <summary>Bundan kısa parçalar genelde bir köprü, merdiven ya da kopuk bir artık.</summary>
    public const double MinLengthMeters = 500;

    /// <summary>
    /// İki parça arasındaki bu kadarlık boşluk düz çizgiyle köprülenir. OSM'de rotalar sık sık
    /// birkaç yüz metre kopuk çizilir (gerçek örnek: Köyceğiz kıyı rotasında 479 m ve 236 m).
    /// Daha büyük boşlukta yeni bir bölüm başlar.
    /// </summary>
    public const double MaxGapMeters = 500;

    /// <summary>
    /// Sırayla zincirlerken sadece gerçekten değen parçalar birleşir. Boşlukları hemen köprülersek,
    /// o boşluğu dolduran parça listede daha sonra geliyorsa çizgi geri dönüşlü olur.
    /// Boşluklar sonraki adımda, en küçüğünden başlanarak köprülenir.
    /// </summary>
    public const double TouchMeters = 20;

    /// <summary>Bundan uzun bölümler etaplara bölünür.</summary>
    public const double MaxSingleTrailMeters = 20_000;

    /// <summary>
    /// Hedef etap uzunluğu: rahat bir günlük yürüyüş. 12 km'lik zorluk eşiğinden bilerek uzak:
    /// ~12 km'lik etaplarda bazıları 12,1 km çıkıp "Zor", komşusu 11,9 km çıkıp "Orta" oluyordu.
    /// </summary>
    public const double TargetStageMeters = 10_000;

    public static class SkipReason
    {
        public const string NoName = "adı yok";
        public const string NoGeometry = "çizgisi yok";
        public const string TooShort = "çok kısa";
    }

    public sealed record Result(IReadOnlyList<Trail> Trails, string? SkipReason);

    public static Result Map(OsmRoute route, Guid ownerId, DateTime nowUtc)
    {
        var name = Tag(route, "name:tr") ?? Tag(route, "name") ?? Tag(route, "name:en") ?? Tag(route, "ref")
            ?? NameFromEnds(route);
        if (name is null) return Skip(SkipReason.NoName);

        var sections = BuildSections(route.Ways);
        if (sections.Count == 0) return Skip(SkipReason.NoGeometry);

        var stages = sections
            .Where(s => LengthMeters(s) >= MinLengthMeters)
            .SelectMany(SplitIntoStages)
            .ToList();
        if (stages.Count == 0) return Skip(SkipReason.TooShort);

        var sacDifficulty = DifficultyFromSacScale(Tag(route, "sac_scale"));
        var description = Tag(route, "description:tr") ?? Tag(route, "description")
            ?? (Tag(route, "from") is { } from && Tag(route, "to") is { } to ? $"{from} → {to}" : null);

        var trails = stages.Select((coords, i) =>
        {
            var points = coords.Select(c => new TrackPointDto(c.Y, c.X)).ToList();
            var metrics = TrailMetricsCalculator.Calculate(points);
            var stageNote = stages.Count > 1 ? $" ({i + 1}/{stages.Count})" : "";

            return new Trail
            {
                Id = Guid.NewGuid(),
                UserId = ownerId,
                OsmId = route.Id,
                OsmStage = i + 1,
                Title = Truncate(name, 120 - stageNote.Length) + stageNote,
                Description = Describe(description, i, stages.Count),
                Difficulty = sacDifficulty ?? metrics.SuggestedDifficulty,
                DistanceMeters = metrics.DistanceMeters,
                ElevationGainMeters = 0,  // OSM'de irtifa yok
                HasElevation = false,
                DurationSeconds = null,   // kimse bu rotayı bizim uygulamayla yürümedi
                EstimatedMinutes = metrics.EstimatedMinutes,
                // Path sütunu LineStringZ: irtifa bilinmediği için Z = 0 (HasElevation=false, kullanılmaz).
                Path = Geography.Factory.CreateLineString(coords.Select(c => new CoordinateZ(c.X, c.Y, 0)).ToArray<Coordinate>()),
                StartPoint = Geography.Point(coords[0].Y, coords[0].X),
                IsPublic = true,
                CreatedAt = nowUtc
            };
        }).ToList();

        return new Result(trails, null);

        static Result Skip(string why) => new([], why);
    }

    /// <summary>
    /// Yol parçalarını bölümlere (kesintisiz çizgilere) dönüştürür:
    /// 1) OSM'deki üye sırasıyla, birbirine değen parçaları uç uca ekle; gerekirse ters çevir.
    /// 2) Değmeyen parça yeni bölüm başlatır.
    /// 3) Bölümleri uçları en yakın olan çiftten başlayarak birleştir (MaxGapMeters'a kadar).
    ///    Böylece önce gerçekten bitişik olanlar, sonra küçük boşluklar birleşir; üye sırası karışık olsa da.
    /// </summary>
    public static List<List<Coordinate>> BuildSections(IReadOnlyList<Coordinate[]> ways)
    {
        var sections = new List<List<Coordinate>>();
        List<Coordinate>? current = null;
        var onlyOneWay = false; // bölümde henüz tek parça var mı (yönü belli değil)

        foreach (var way in ways.Where(w => w.Length >= 2))
        {
            if (current is not null)
            {
                // Bölümün ilk parçasının yönü bilinmiyordu: yeni parça onun BAŞINA daha yakınsa çevir.
                if (onlyOneWay &&
                    Math.Min(Distance(current[0], way[0]), Distance(current[0], way[^1])) <
                    Math.Min(Distance(current[^1], way[0]), Distance(current[^1], way[^1])))
                    current.Reverse();

                if (TryAppend(current, way))
                {
                    onlyOneWay = false;
                    continue;
                }
            }

            current = [.. way];
            sections.Add(current);
            onlyOneWay = true;
        }

        MergeNearbySections(sections);
        return sections;
    }

    /// <summary>Parçayı bölümün sonuna ekler (gerekirse ters çevirerek). Değmiyorsa false.</summary>
    private static bool TryAppend(List<Coordinate> section, Coordinate[] way)
    {
        var end = section[^1];
        var toStart = Distance(end, way[0]);
        var toEnd = Distance(end, way[^1]);
        if (Math.Min(toStart, toEnd) > TouchMeters) return false;

        var ordered = toStart <= toEnd ? way : way.Reverse().ToArray();
        // Ortak nokta iki kez yazılmasın.
        section.AddRange(Distance(end, ordered[0]) < 1 ? ordered.Skip(1) : ordered);
        return true;
    }

    private static void MergeNearbySections(List<List<Coordinate>> sections)
    {
        while (sections.Count > 1)
        {
            // Uçları birbirine en yakın iki bölümü bul (4 olası yön kombinasyonu).
            (int A, int B, bool ReverseA, bool ReverseB, double Gap) best = (-1, -1, false, false, double.MaxValue);
            for (var a = 0; a < sections.Count; a++)
            for (var b = a + 1; b < sections.Count; b++)
            {
                var (sa, sb) = (sections[a], sections[b]);
                Consider(Distance(sa[^1], sb[0]), false, false); // a → b
                Consider(Distance(sa[^1], sb[^1]), false, true); // a → b ters
                Consider(Distance(sa[0], sb[0]), true, false);   // a ters → b
                Consider(Distance(sa[0], sb[^1]), true, true);   // a ters → b ters

                void Consider(double gap, bool reverseA, bool reverseB)
                {
                    if (gap < best.Gap) best = (a, b, reverseA, reverseB, gap);
                }
            }

            if (best.Gap > MaxGapMeters) return;

            var first = sections[best.A];
            var second = sections[best.B];
            if (best.ReverseA) first.Reverse();
            if (best.ReverseB) second.Reverse();
            first.AddRange(Distance(first[^1], second[0]) < 1 ? second.Skip(1) : second);
            sections.RemoveAt(best.B);
        }
    }

    /// <summary>
    /// Uzun bölümü yaklaşık eşit etaplara böler: 107 km → 11 etap × ~9,7 km.
    /// Etaplar bir noktada birleşir: birinin bitişi sonrakinin başlangıcıdır.
    /// </summary>
    public static IEnumerable<List<Coordinate>> SplitIntoStages(List<Coordinate> section)
    {
        var total = LengthMeters(section);
        if (total <= MaxSingleTrailMeters)
        {
            yield return section;
            yield break;
        }

        var count = (int)Math.Round(total / TargetStageMeters);
        var stageLength = total / count;
        var stage = new List<Coordinate> { section[0] };
        var walked = 0d;
        var produced = 0;

        for (var i = 1; i < section.Count; i++)
        {
            walked += Distance(section[i - 1], section[i]);
            stage.Add(section[i]);

            // Son etap kalanların hepsini alır, yuvarlama yüzünden minicik bir etap kalmasın.
            if (walked >= stageLength && produced < count - 1 && i < section.Count - 1)
            {
                yield return stage;
                produced++;
                stage = [section[i]];
                walked = 0;
            }
        }

        if (stage.Count >= 2) yield return stage;
    }

    /// <summary>
    /// OSM'nin SAC ölçeği (İsviçre Alp Kulübü): hiking → kolay, mountain_hiking → orta,
    /// demanding_mountain_hiking ve üstü → zor. Etiket yoksa null (mesafeden tahmin edilir).
    /// </summary>
    public static Difficulty? DifficultyFromSacScale(string? sacScale) => sacScale switch
    {
        "hiking" => Difficulty.Easy,
        "mountain_hiking" => Difficulty.Moderate,
        "demanding_mountain_hiking" or "alpine_hiking" or "demanding_alpine_hiking" or "difficult_alpine_hiking" => Difficulty.Hard,
        _ => null
    };

    public static double LengthMeters(IReadOnlyList<Coordinate> coords)
    {
        var sum = 0d;
        for (var i = 1; i < coords.Count; i++) sum += Distance(coords[i - 1], coords[i]);
        return sum;
    }

    private static double Distance(Coordinate a, Coordinate b) =>
        TrailMetricsCalculator.HaversineMeters(new TrackPointDto(a.Y, a.X), new TrackPointDto(b.Y, b.X));

    private static string Describe(string? description, int index, int count)
    {
        var parts = new List<string>();
        if (description is not null) parts.Add(description);
        if (count > 1) parts.Add($"Uzun parkurun {index + 1}. etabı (toplam {count} etap).");
        parts.Add("Kaynak: OpenStreetMap");
        return Truncate(string.Join("\n\n", parts), 2000);
    }

    /// <summary>
    /// Adı yazılmamış ama ucu belli rotalar: "Kirme – Kabak". Efeler Yolu'nun 27 etabı OSM'de böyle; parkurun adı
    /// sadece web adresinden anlaşılıyor, o yüzden bilinen adresler ada çevrilir:
    /// "Efeler Yolu 1. etap: Kavaklıdere – Nazarköy".
    /// </summary>
    private static string? NameFromEnds(OsmRoute route)
    {
        if (Tag(route, "from") is not { } from || Tag(route, "to") is not { } to) return null;

        var ends = $"{from} – {to}";
        var isEfeler = Tag(route, "website")?.Contains("efeleryolu.com", StringComparison.OrdinalIgnoreCase) == true;
        if (!isEfeler) return ends;
        return Tag(route, "stage") is { } stage ? $"Efeler Yolu {stage}. etap: {ends}" : $"Efeler Yolu: {ends}";
    }

    private static string? Tag(OsmRoute route, string key) =>
        route.Tags.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value.Trim() : null;

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..(max - 1)] + "…";
}
