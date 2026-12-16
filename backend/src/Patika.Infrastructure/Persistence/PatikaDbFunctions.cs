namespace Patika.Infrastructure.Persistence;

/// <summary>
/// Veritabanında tanımlı fonksiyonlar. C#'ta çağrılmaz; LINQ sorgusunda kullanılınca EF bunları SQL'e çevirir.
/// </summary>
public static class PatikaDbFunctions
{
    /// <summary>
    /// patika_search_key(text): arama için sadeleştirilmiş metin. Aksanlar kalkar, küçük harfe döner:
    /// "Karia Yolu - Muğla" → "karia yolu - mugla", "IŞIKLI" → "isikli", "İğneada" → "igneada".
    /// Böylece "mugla" yazan da "Muğla"yı bulur. Tanımı ve indeksi AddTrailTitleSearch migration'ında.
    /// </summary>
    public const string SearchKeySqlName = "patika_search_key";

    public static string SearchKey(string text) =>
        throw new NotSupportedException("Sadece veritabanı sorgularında kullanılabilir.");
}
