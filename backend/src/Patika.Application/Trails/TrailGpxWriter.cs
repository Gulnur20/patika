using System.Globalization;
using System.Text;
using System.Xml;
using Patika.Domain.Entities;

namespace Patika.Application.Trails;

/// <summary>İndirilecek dosya: adı ve içeriği.</summary>
public sealed record GpxFile(string FileName, byte[] Content)
{
    public const string ContentType = "application/gpx+xml";
}

/// <summary>
/// Rotayı GPX 1.1 dosyasına çevirir. GPX, GPS cihazlarının ve yürüyüş uygulamalarının
/// (Garmin, Wikiloc, Google Earth...) ortak dili: rota başka bir uygulamada açılabilir.
/// Biçim: https://www.topografix.com/GPX/1/1/
/// </summary>
public static class TrailGpxWriter
{
    private const string Ns = "http://www.topografix.com/GPX/1/1";
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture; // Türkçe sistemde de 37.5, 37,5 değil

    public static GpxFile Write(Trail trail)
    {
        using var stream = new MemoryStream();
        using (var xml = XmlWriter.Create(stream, new XmlWriterSettings
               {
                   Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), // BOM yok
                   Indent = true,
                   Async = false
               }))
        {
            xml.WriteStartDocument();
            xml.WriteStartElement("gpx", Ns);
            xml.WriteAttributeString("version", "1.1");
            xml.WriteAttributeString("creator", "Patika");
            xml.WriteAttributeString("xmlns", "xsi", null, "http://www.w3.org/2001/XMLSchema-instance");
            xml.WriteAttributeString("xsi", "schemaLocation", null, $"{Ns} {Ns}/gpx.xsd");

            // GPX şemasında sıra önemli: name, desc, author, copyright, link, time.
            xml.WriteStartElement("metadata", Ns);
            xml.WriteElementString("name", Ns, trail.Title);
            if (trail.Description is { } description) xml.WriteElementString("desc", Ns, description);
            if (trail.User?.UserName is { } owner)
            {
                xml.WriteStartElement("author", Ns);
                xml.WriteElementString("name", Ns, owner);
                xml.WriteEndElement();
            }
            if (trail.OsmId is { } osmId)
            {
                // OpenStreetMap verisi ODbL lisanslı: kaynağı ve lisansı dosyada da belirtmek gerekiyor.
                xml.WriteStartElement("copyright", Ns);
                xml.WriteAttributeString("author", "OpenStreetMap katkıcıları");
                xml.WriteElementString("license", Ns, "https://opendatacommons.org/licenses/odbl/1-0/");
                xml.WriteEndElement();

                xml.WriteStartElement("link", Ns);
                xml.WriteAttributeString("href", $"https://www.openstreetmap.org/relation/{osmId.ToString(Inv)}");
                xml.WriteElementString("text", Ns, "OpenStreetMap");
                xml.WriteEndElement();
            }
            xml.WriteElementString("time", Ns, Utc(trail.CreatedAt));
            xml.WriteEndElement(); // metadata

            xml.WriteStartElement("trk", Ns);
            xml.WriteElementString("name", Ns, trail.Title);
            xml.WriteElementString("type", Ns, "hiking");
            xml.WriteStartElement("trkseg", Ns);
            var coordinates = trail.Path.Coordinates;
            var times = trail.PointTimes?.Length == coordinates.Length ? trail.PointTimes : null;
            for (var i = 0; i < coordinates.Length; i++)
            {
                var c = coordinates[i];
                xml.WriteStartElement("trkpt", Ns);
                xml.WriteAttributeString("lat", c.Y.ToString("0.#######", Inv)); // 7 basamak ≈ 1 cm
                xml.WriteAttributeString("lon", c.X.ToString("0.#######", Inv));
                // İrtifa bilinmiyorsa hiç yazmıyoruz: "0 m" yazmak deniz seviyesi demek olur.
                if (trail.HasElevation && !double.IsNaN(c.Z))
                    xml.WriteElementString("ele", Ns, c.Z.ToString("0.#", Inv));
                // Şemada sıra: ele, time. Saatle başka uygulamalar süreyi ve hızı da gösterebiliyor.
                if (times is not null)
                    xml.WriteElementString("time", Ns, Utc(times[i]));
                xml.WriteEndElement();
            }
            xml.WriteEndElement(); // trkseg
            xml.WriteEndElement(); // trk

            xml.WriteEndElement(); // gpx
        }

        return new GpxFile(FileNameFor(trail.Title), stream.ToArray());
    }

    /// <summary>Veritabanından gelen saat UTC'dir; GPX "2026-12-16T08:00:05Z" biçimini bekler.</summary>
    private static string Utc(DateTime time) =>
        DateTime.SpecifyKind(time, DateTimeKind.Utc).ToString("yyyy-MM-ddTHH:mm:ssZ", Inv);

    /// <summary>"Karia Yolu - Muğla (1/11)" → "karia-yolu-mugla-1-11.gpx": her sistemde sorunsuz dosya adı.</summary>
    public static string FileNameFor(string title)
    {
        var sb = new StringBuilder();
        // ç→c, ö→o... için harfi aksanından ayır (FormD), aksanı at. "ı" ayrışmadığı için elle.
        foreach (var ch in title.Replace('ı', 'i').Replace('İ', 'I').Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsAsciiLetterOrDigit(ch)) sb.Append(char.ToLowerInvariant(ch));
            else if (sb.Length > 0 && sb[^1] != '-') sb.Append('-');
        }

        var name = sb.ToString().Trim('-');
        if (name.Length > 60) name = name[..60].TrimEnd('-');
        return (name.Length > 0 ? name : "rota") + ".gpx";
    }
}
