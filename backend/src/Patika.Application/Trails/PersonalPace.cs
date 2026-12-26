namespace Patika.Application.Trails;

/// <summary>Geçmiş bir yürüyüş: gerçekte kaç saniye sürdü, uygulama kaç dakika tahmin etmişti.</summary>
public sealed record PaceWalk(int DurationSeconds, int EstimatedMinutes);

/// <summary>
/// GET /api/trails/mine/pace. Factor: tahmini süreyi bununla çarp (1,2 = ortalamadan %20 yavaş).
/// Yeterli yürüyüş yoksa null.
/// </summary>
public sealed record PersonalPaceResponse(double? Factor, int WalkCount);

/// <summary>
/// "Bu rotayı SEN ne kadar sürede yürürsün?" Naismith tahmini herkes için aynı; son yürüyüşlerde gerçek
/// sürenin tahmine oranına bakıp kişiye göre düzeltiyoruz. Molalar da süreye dahil: önemli olan eve kaçta dönüleceği.
/// </summary>
public static class PersonalPace
{
    /// <summary>Son kaç yürüyüşe bakılır: kondisyon değiştikçe tahmin de değişsin.</summary>
    public const int RecentWalks = 20;

    /// <summary>Bundan az yürüyüşle kişisel tahmin verilmez.</summary>
    public const int MinWalks = 3;

    /// <summary>Çok kısa yürüyüşler (ör. 5 dakikalık deneme kaydı) hız hakkında bir şey söylemez.</summary>
    public const int MinEstimatedMinutes = 10;

    /// <summary>Bu aralığın dışı yürüyüş değildir: araba/bisiklet ya da kapatılması unutulmuş kayıt.</summary>
    public const double MinRatio = 0.4, MaxRatio = 3;

    public static PersonalPaceResponse Calculate(IEnumerable<PaceWalk> walks)
    {
        var ratios = walks
            .Where(w => w.EstimatedMinutes >= MinEstimatedMinutes)
            .Select(w => w.DurationSeconds / 60.0 / w.EstimatedMinutes)
            .Where(r => r is >= MinRatio and <= MaxRatio)
            .Order()
            .ToList();
        if (ratios.Count < MinWalks) return new(null, ratios.Count);

        // Ortanca: uzun mola verilen tek bir yürüyüş sonucu kaydırmasın.
        var middle = ratios.Count / 2;
        var median = ratios.Count % 2 == 1 ? ratios[middle] : (ratios[middle - 1] + ratios[middle]) / 2;
        return new(Math.Round(median, 3), ratios.Count);
    }
}
