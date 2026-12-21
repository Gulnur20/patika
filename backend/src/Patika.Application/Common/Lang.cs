namespace Patika.Application.Common;

/// <summary>
/// Kullanıcıya dönen mesajların dili. Uygulama her istekte "Accept-Language" başlığını gönderir;
/// sunucu ona göre Türkçe ya da İngilizce cevap verir. Başlık yoksa ya da başka bir dilse Türkçe.
/// Sadece mesajlar değişir: sayı ve tarih biçimleri (CultureInfo) olduğu gibi kalır.
/// </summary>
public static class Lang
{
    // Her istek kendi akışında çalışır; AsyncLocal değeri o isteğin içinde kalır, diğerlerine sızmaz.
    private static readonly AsyncLocal<bool> english = new();

    public static bool IsEnglish
    {
        get => english.Value;
        set => english.Value = value;
    }

    /// <summary>İsteğin diline göre Türkçe ya da İngilizce metni seçer.</summary>
    public static string Pick(string tr, string en) => english.Value ? en : tr;

    /// <summary>
    /// "Accept-Language" başlığından İngilizce mi istendiğini bulur. Türkçe ve İngilizce
    /// içinden önceliği (q) en yüksek olan seçilir; ikisi de yoksa Türkçe.
    /// Örnek: "en-GB" → İngilizce, "de, en;q=0.5" → İngilizce, "tr, en;q=0.9" → Türkçe.
    /// </summary>
    public static bool PrefersEnglish(string? acceptLanguage)
    {
        if (string.IsNullOrWhiteSpace(acceptLanguage)) return false;

        var best = (Lang: "", Quality: -1.0);
        foreach (var part in acceptLanguage.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var pieces = part.Split(';', StringSplitOptions.TrimEntries);
            var code = pieces[0].Split('-')[0].ToLowerInvariant();
            if (code is not ("tr" or "en")) continue;

            var quality = 1.0;
            foreach (var parameter in pieces.Skip(1))
                if (parameter.StartsWith("q=", StringComparison.OrdinalIgnoreCase)
                    && double.TryParse(parameter[2..], System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out var q))
                    quality = q;

            // Eşit öncelikte önce yazılan kazanır.
            if (quality > 0 && quality > best.Quality) best = (code, quality);
        }
        return best.Lang == "en";
    }
}
