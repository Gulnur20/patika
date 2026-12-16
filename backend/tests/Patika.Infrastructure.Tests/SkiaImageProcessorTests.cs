using System.Buffers.Binary;
using System.Text;
using Patika.Infrastructure.Images;
using SkiaSharp;

namespace Patika.Infrastructure.Tests;

public class SkiaImageProcessorTests
{
    private readonly SkiaImageProcessor _processor = new();

    [Fact]
    public void LargePhoto_IsShrunk_AndThumbnailMade()
    {
        var jpeg = TestImage.Jpeg(4000, 3000);

        var result = _processor.Process(new MemoryStream(jpeg));

        Assert.Equal((1600, 1200), (result.Width, result.Height));
        using var full = SKBitmap.Decode(result.Full);
        using var thumb = SKBitmap.Decode(result.Thumbnail);
        Assert.Equal((1600, 1200), (full.Width, full.Height));
        Assert.Equal((400, 300), (thumb.Width, thumb.Height));
        Assert.True(result.Full.Length < jpeg.Length);
    }

    [Fact]
    public void SmallPhoto_IsNotEnlarged()
    {
        var result = _processor.Process(new MemoryStream(TestImage.Jpeg(300, 200)));

        Assert.Equal((300, 200), (result.Width, result.Height));
    }

    [Fact]
    public void SidewaysPhoto_IsTurnedUpright_AndExifRemoved()
    {
        // Telefonun kaydettiği gibi: yatay piksel (sol yarı kırmızı, sağ yarı mavi) + "90° saat yönünde çevir" notu.
        var stored = TestImage.Jpeg(400, 200, left: SKColors.Red, right: SKColors.Blue);
        var withExif = TestImage.WithExifOrientation(stored, orientation: 6);

        var result = _processor.Process(new MemoryStream(withExif));

        // Saat yönünde çevrilince sol yarı üste, sağ yarı alta gelir.
        Assert.Equal((200, 400), (result.Width, result.Height));
        using var upright = SKBitmap.Decode(result.Full);
        AssertColorNear(SKColors.Red, upright.GetPixel(100, 50));
        AssertColorNear(SKColors.Blue, upright.GetPixel(100, 350));

        // Yeni dosyada EXIF yok: telefonun yazdığı bilgiler (cihaz, konum) sunucuda saklanmıyor.
        Assert.DoesNotContain("Exif", Encoding.Latin1.GetString(result.Full));
    }

    [Fact]
    public void TransparentPng_GetsWhiteBackground()
    {
        using var bitmap = new SKBitmap(new SKImageInfo(50, 50, SKColorType.Rgba8888, SKAlphaType.Premul));
        bitmap.Erase(SKColors.Transparent);
        using var png = bitmap.Encode(SKEncodedImageFormat.Png, 100);

        var result = _processor.Process(new MemoryStream(png.ToArray()));

        using var jpeg = SKBitmap.Decode(result.Full);
        AssertColorNear(SKColors.White, jpeg.GetPixel(25, 25));
    }

    [Fact]
    public void NotAnImage_IsRejected()
    {
        var text = new MemoryStream("bu bir fotoğraf değil"u8.ToArray());

        var e = Assert.Throws<FormatException>(() => _processor.Process(text));

        Assert.Contains("JPEG, PNG ya da WebP", e.Message);
    }

    [Fact]
    public void HugeDimensions_AreRejected_WithoutDecoding()
    {
        // Birkaç yüz baytlık ama "20000 × 20000 piksel" diyen dosya: açılsa 1,6 GB bellek isterdi.
        var bomb = TestImage.PngHeader(20_000, 20_000);

        var e = Assert.Throws<FormatException>(() => _processor.Process(new MemoryStream(bomb)));

        Assert.Contains("megapiksel", e.Message);
    }

    [Theory]
    [InlineData(SKEncodedOrigin.TopLeft)]
    [InlineData(SKEncodedOrigin.TopRight)]
    [InlineData(SKEncodedOrigin.BottomRight)]
    [InlineData(SKEncodedOrigin.BottomLeft)]
    [InlineData(SKEncodedOrigin.LeftTop)]
    [InlineData(SKEncodedOrigin.RightTop)]
    [InlineData(SKEncodedOrigin.RightBottom)]
    [InlineData(SKEncodedOrigin.LeftBottom)]
    public void OrientationMatrix_KeepsImageInsideTheCanvas(SKEncodedOrigin origin)
    {
        const int w = 400, h = 200;
        var m = SkiaImageProcessor.OrientationMatrix(origin, w, h);
        var sideways = origin >= SKEncodedOrigin.LeftTop;
        var (outW, outH) = sideways ? ((float)h, (float)w) : (w, h);

        var corners = new[] { new SKPoint(0, 0), new SKPoint(w, 0), new SKPoint(0, h), new SKPoint(w, h) }
            .Select(m.MapPoint)
            .Select(p => (p.X, p.Y))
            .ToHashSet();

        // Dört köşe yine dört köşeye düşer (sadece yerleri değişir): resim kaymaz, kesilmez.
        Assert.Equal(new[] { (0f, 0f), (outW, 0f), (0f, outH), (outW, outH) }.Order(), corners.Order());
    }

    private static void AssertColorNear(SKColor expected, SKColor actual)
    {
        // JPEG kayıplı: renkler birkaç birim kayabilir.
        Assert.InRange(Math.Abs(expected.Red - actual.Red), 0, 30);
        Assert.InRange(Math.Abs(expected.Green - actual.Green), 0, 30);
        Assert.InRange(Math.Abs(expected.Blue - actual.Blue), 0, 30);
    }
}

/// <summary>Testler için küçük resim dosyaları üretir.</summary>
internal static class TestImage
{
    public static byte[] Jpeg(int width, int height, SKColor? left = null, SKColor? right = null)
    {
        using var surface = SKSurface.Create(new SKImageInfo(width, height));
        surface.Canvas.Clear(left ?? SKColors.ForestGreen);
        using var paint = new SKPaint { Color = right ?? SKColors.ForestGreen };
        surface.Canvas.DrawRect(width / 2f, 0, width / 2f, height, paint);
        using var image = surface.Snapshot();
        using var data = image.Encode(SKEncodedImageFormat.Jpeg, 90);
        return data.ToArray();
    }

    /// <summary>JPEG'in başına (SOI'den hemen sonra) tek bilgili bir EXIF bölümü ekler: yön (Orientation).</summary>
    public static byte[] WithExifOrientation(byte[] jpeg, ushort orientation)
    {
        byte[] tiff =
        [
            (byte)'M', (byte)'M', 0x00, 0x2A, 0x00, 0x00, 0x00, 0x08, // büyük uçlu TIFF başlığı, ilk IFD 8. baytta
            0x00, 0x01,                                             // 1 kayıt
            0x01, 0x12, 0x00, 0x03, 0x00, 0x00, 0x00, 0x01,         // etiket 0x0112 (Orientation), SHORT, 1 adet
            (byte)(orientation >> 8), (byte)orientation, 0x00, 0x00,
            0x00, 0x00, 0x00, 0x00                                  // başka IFD yok
        ];
        var payload = "Exif\0\0"u8.ToArray().Concat(tiff).ToArray();
        var length = (ushort)(payload.Length + 2);
        byte[] app1 = [0xFF, 0xE1, (byte)(length >> 8), (byte)length, .. payload];

        return [.. jpeg[..2], .. app1, .. jpeg[2..]];
    }

    /// <summary>Sadece başlığı olan bir PNG: boyutu söyler ama gerçek piksel verisi yok.</summary>
    public static byte[] PngHeader(int width, int height)
    {
        var ihdr = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr, width);
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4), height);
        ihdr[8] = 8; // bit derinliği
        ihdr[9] = 2; // RGB

        return
        [
            0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A,
            .. Chunk("IHDR", ihdr),
            .. Chunk("IDAT", [0x78, 0x9C, 0x03, 0x00, 0x00, 0x00, 0x00, 0x01]),
            .. Chunk("IEND", [])
        ];
    }

    private static byte[] Chunk(string type, byte[] data)
    {
        var typeBytes = Encoding.ASCII.GetBytes(type);
        var chunk = new byte[12 + data.Length];
        BinaryPrimitives.WriteInt32BigEndian(chunk, data.Length);
        typeBytes.CopyTo(chunk, 4);
        data.CopyTo(chunk, 8);
        BinaryPrimitives.WriteUInt32BigEndian(chunk.AsSpan(8 + data.Length), Crc32([.. typeBytes, .. data]));
        return chunk;
    }

    private static uint Crc32(byte[] bytes)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in bytes)
        {
            crc ^= b;
            for (var i = 0; i < 8; i++)
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
        }
        return ~crc;
    }
}
