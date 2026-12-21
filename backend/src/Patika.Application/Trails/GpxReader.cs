using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using Patika.Application.Common;

namespace Patika.Application.Trails;

/// <summary>GPX dosyasından okunanlar.</summary>
public sealed record ParsedGpx(string? Name, string? Description, IReadOnlyList<TrackPointDto> Points);

/// <summary>
/// Başka uygulamaların (Wikiloc, Strava, Garmin...) GPX dosyasını okur. GPX 1.0 ve 1.1 desteklenir:
/// ikisinin namespace'i farklı olduğu için öğeler sadece yerel adlarıyla (trkpt, ele...) aranır.
/// Dosya bozuksa anlaşılır mesajlı FormatException fırlatır.
/// </summary>
public static class GpxReader
{
    private static readonly XmlReaderSettings Safe = new()
    {
        // Güvenlik: dışarıdan gelen XML'de DTD yasak. Yoksa "XML bombası" ya da sunucudaki
        // dosyaları okumaya çalışan dış varlık (XXE) saldırıları mümkün olur.
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        IgnoreComments = true,
        IgnoreWhitespace = true
    };

    public static ParsedGpx Read(Stream stream)
    {
        XDocument doc;
        try
        {
            using var reader = XmlReader.Create(stream, Safe);
            doc = XDocument.Load(reader);
        }
        catch (XmlException)
        {
            throw new FormatException(Lang.Pick("Dosya okunamadı: geçerli bir GPX (XML) dosyası değil.", "Could not read the file: not a valid GPX (XML) file."));
        }

        var root = doc.Root;
        if (root is null || root.Name.LocalName != "gpx")
            throw new FormatException(Lang.Pick("Bu bir GPX dosyası değil.", "This is not a GPX file."));

        // Önce kaydedilmiş iz (track); yoksa planlanmış rota (route). Tek tek işaretler (wpt) yol değil.
        var tracks = Children(root, "trk").ToList();
        var routes = Children(root, "rte").ToList();
        var pointElements = tracks.Count > 0
            ? tracks.SelectMany(t => Children(t, "trkseg")).SelectMany(s => Children(s, "trkpt")).ToList()
            : routes.SelectMany(r => Children(r, "rtept")).ToList();

        if (pointElements.Count == 0)
            throw new FormatException(Lang.Pick("Dosyada yürüyüş izi (track) ya da rota bulunamadı.", "No track or route found in the file."));

        var points = pointElements.Select((e, i) => ReadPoint(e, i + 1)).ToList();

        // GPX 1.1: metadata/name; GPX 1.0: doğrudan gpx/name; yoksa izin/rotanın adı.
        var metadata = Children(root, "metadata").FirstOrDefault();
        var first = tracks.FirstOrDefault() ?? routes.FirstOrDefault();
        var name = Text(metadata, "name") ?? Text(root, "name") ?? Text(first, "name");
        var description = Text(metadata, "desc") ?? Text(root, "desc") ?? Text(first, "desc");

        return new ParsedGpx(name, description, points);
    }

    private static TrackPointDto ReadPoint(XElement e, int number)
    {
        if (!TryNumber((string?)e.Attribute("lat"), out var lat) || !TryNumber((string?)e.Attribute("lon"), out var lon))
            throw new FormatException($"{number}. noktanın enlem/boylam bilgisi okunamadı.");

        double? elevation = TryNumber(Text(e, "ele"), out var ele) ? ele : null;

        DateTimeOffset? time = DateTimeOffset.TryParse(Text(e, "time"), CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal, out var t) ? t : null;

        return new TrackPointDto(lat, lon, elevation, time);
    }

    // Türkçe sistemde de "37.5" doğru okunsun diye her zaman invariant.
    private static bool TryNumber(string? text, out double value) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && double.IsFinite(value);

    private static IEnumerable<XElement> Children(XElement parent, string localName) =>
        parent.Elements().Where(e => e.Name.LocalName == localName);

    private static string? Text(XElement? parent, string localName) =>
        parent is null ? null : Children(parent, localName).FirstOrDefault()?.Value.Trim() is { Length: > 0 } s ? s : null;
}
