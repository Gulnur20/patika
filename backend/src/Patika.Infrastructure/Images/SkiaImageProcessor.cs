using Patika.Application.Abstractions;
using Patika.Application.Common;
using SkiaSharp;

namespace Patika.Infrastructure.Images;

/// <summary>
/// Telefondan gelen fotoğrafı olduğu gibi saklamıyoruz; SkiaSharp ile açıp YENİDEN çiziyoruz:
///  • Dik çevirme: telefonlar dikey fotoğrafı yatay kaydedip "90° çevir" notu (EXIF) düşer; o not
///    yeni dosyada olmadığı için döndürmeyi burada kendimiz yapıyoruz.
///  • Gizlilik: yeni JPEG'de EXIF yok. Cihaz modeli, seri numarası, ev konumu vb. sızmaz.
///  • Boyut: 1600 px'e küçültülür (~200 KB) + listeler için 400 px önizleme.
///  • Güvenlik: resim gibi görünen ama resim olmayan dosyalar açılamaz, reddedilir.
/// </summary>
public sealed class SkiaImageProcessor : IImageProcessor
{
    public const int FullMaxEdge = 1600;
    public const int ThumbnailMaxEdge = 400;

    /// <summary>
    /// Küçük bir dosya açılınca devasa bir resme dönüşebilir ("decompression bomb"). Piksel sayısını
    /// açmadan, dosyanın başlığından okuyup sınırlıyoruz. 50 MP: bugünkü telefon kameralarına yeter.
    /// </summary>
    public const long MaxSourcePixels = 50_000_000;

    private const int FullQuality = 82;
    private const int ThumbnailQuality = 75;

    private static readonly SKSamplingOptions Smooth = new(SKFilterMode.Linear, SKMipmapMode.Linear);

    public ProcessedPhoto Process(Stream image)
    {
        using var data = SKData.Create(image);
        using var codec = (data is null ? null : SKCodec.Create(data))
            ?? throw new FormatException(Lang.Pick("Dosya açılamadı: JPEG, PNG ya da WebP biçiminde bir fotoğraf seç.", "Could not open the file: choose a JPEG, PNG or WebP photo."));

        var info = codec.Info;
        if (info.Width <= 0 || info.Height <= 0)
            throw new FormatException(Lang.Pick("Fotoğraf okunamadı.", "Could not read the photo."));
        if ((long)info.Width * info.Height > MaxSourcePixels)
            throw new FormatException(Lang.Pick($"Fotoğraf çok büyük (en fazla {MaxSourcePixels / 1_000_000} megapiksel).", $"The photo is too large (at most {MaxSourcePixels / 1_000_000} megapixels)."));

        using var decoded = Decode(codec, FullMaxEdge);
        using var source = SKImage.FromBitmap(decoded);
        using var full = Draw(source, codec.EncodedOrigin, FullMaxEdge);
        using var thumbnail = Draw(full, SKEncodedOrigin.TopLeft, ThumbnailMaxEdge);

        return new ProcessedPhoto(Encode(full, FullQuality), Encode(thumbnail, ThumbnailQuality), full.Width, full.Height);
    }

    /// <summary>
    /// JPEG, açarken 1/2, 1/4, 1/8 oranında küçültebilir: 12 MP'lik fotoğrafın 48 MB'lık tam hâli
    /// bellekte hiç oluşmaz. Ama hedefin altına inmesin; inecekse tam boyut açılır.
    /// </summary>
    private static SKBitmap Decode(SKCodec codec, int maxEdge)
    {
        var info = codec.Info;
        var scale = Math.Min(1f, (float)maxEdge / Math.Max(info.Width, info.Height));
        var size = codec.GetScaledDimensions(scale);
        if (Math.Max(size.Width, size.Height) < Math.Min(maxEdge, Math.Max(info.Width, info.Height)))
            size = new SKSizeI(info.Width, info.Height);

        var target = new SKImageInfo(size.Width, size.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        var bitmap = new SKBitmap(target);
        var result = codec.GetPixels(target, bitmap.GetPixels());

        // IncompleteInput: dosyanın sonu eksik ama okunabilen kısmı var (yarım yüklenmiş fotoğraf); kabul.
        if (result is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
        {
            bitmap.Dispose();
            throw new FormatException(Lang.Pick("Fotoğraf okunamadı: dosya bozuk olabilir.", "Could not read the photo: the file may be damaged."));
        }
        bitmap.SetImmutable();
        return bitmap;
    }

    /// <summary>Resmi dik çevirip en uzun kenarı en fazla maxEdge olacak şekilde beyaz zemine çizer.</summary>
    private static SKImage Draw(SKImage source, SKEncodedOrigin origin, int maxEdge)
    {
        var sideways = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var (width, height) = sideways ? (source.Height, source.Width) : (source.Width, source.Height);

        var scale = Math.Min(1f, (float)maxEdge / Math.Max(width, height));
        var targetWidth = Math.Max(1, (int)Math.Round(width * scale));
        var targetHeight = Math.Max(1, (int)Math.Round(height * scale));

        using var surface = SKSurface.Create(new SKImageInfo(targetWidth, targetHeight, SKColorType.Rgba8888, SKAlphaType.Premul))
            ?? throw new FormatException(Lang.Pick("Fotoğraf işlenemedi.", "Could not process the photo."));
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.White); // JPEG'de saydamlık yok: saydam PNG siyah değil beyaz zeminde görünsün
        canvas.Scale((float)targetWidth / width, (float)targetHeight / height);
        canvas.Concat(OrientationMatrix(origin, source.Width, source.Height));
        canvas.DrawImage(source, 0, 0, Smooth);
        return surface.Snapshot();
    }

    /// <summary>
    /// EXIF yön notuna göre kaydedilmiş pikseli (x, y) ekranda duracağı yere taşıyan dönüşüm.
    /// w, h: kaydedilmiş (çevrilmemiş) resmin boyutları. En yaygını RightTop: "90° saat yönünde çevir".
    /// </summary>
    public static SKMatrix OrientationMatrix(SKEncodedOrigin origin, int w, int h) => origin switch
    {
        //                                          x' = a·x + b·y + c      y' = d·x + e·y + f
        SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, w, /**/ 0, 1, 0, /**/ 0, 0, 1),     // aynalı
        SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, w, /**/ 0, -1, h, /**/ 0, 0, 1), // 180°
        SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, /**/ 0, -1, h, /**/ 0, 0, 1),   // ters aynalı
        SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, /**/ 1, 0, 0, /**/ 0, 0, 1),       // köşegen aynası
        SKEncodedOrigin.RightTop => new SKMatrix(0, -1, h, /**/ 1, 0, 0, /**/ 0, 0, 1),     // 90° saat yönü
        SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, h, /**/ -1, 0, w, /**/ 0, 0, 1), // ters köşegen
        SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, /**/ -1, 0, w, /**/ 0, 0, 1),   // 90° saatin tersi
        _ => SKMatrix.Identity
    };

    private static byte[] Encode(SKImage image, int quality)
    {
        using var data = image.Encode(SKEncodedImageFormat.Jpeg, quality);
        return data.ToArray();
    }
}
