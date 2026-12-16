using System.Globalization;
using System.Text;
using NetTopologySuite.Geometries;
using Patika.Application.Common;
using Patika.Application.Trails;
using Patika.Domain.Entities;

namespace Patika.Application.Tests;

public class GpxReaderTests
{
    private static ParsedGpx Read(string xml) => GpxReader.Read(new MemoryStream(Encoding.UTF8.GetBytes(xml)));

    // Strava/Garmin tarzı GPX 1.1: iki parça (ör. mola verilmiş) ve uzantılar.
    private const string Gpx11 = """
        <?xml version="1.0" encoding="UTF-8"?>
        <gpx version="1.1" creator="Başka Uygulama" xmlns="http://www.topografix.com/GPX/1/1">
          <metadata><name>Sabah yürüyüşü</name><desc>Göl çevresi</desc></metadata>
          <trk>
            <name>İz adı</name>
            <trkseg>
              <trkpt lat="40.6" lon="31.6"><ele>1000.5</ele><time>2026-05-10T06:00:00Z</time></trkpt>
              <trkpt lat="40.601" lon="31.6"><ele>1010</ele><time>2026-05-10T06:01:00Z</time><extensions><hr>120</hr></extensions></trkpt>
            </trkseg>
            <trkseg>
              <trkpt lat="40.602" lon="31.6"><time>2026-05-10T06:30:00Z</time></trkpt>
            </trkseg>
          </trk>
          <wpt lat="1" lon="1"><name>Çeşme</name></wpt>
        </gpx>
        """;

    [Fact]
    public void Gpx11_ReadsNameDescriptionAndAllSegments()
    {
        var gpx = Read(Gpx11);

        Assert.Equal("Sabah yürüyüşü", gpx.Name);
        Assert.Equal("Göl çevresi", gpx.Description);
        Assert.Equal(3, gpx.Points.Count); // iki parça birleşti; işaret noktası (wpt) yol değil
        Assert.Equal(new TrackPointDto(40.6, 31.6, 1000.5, new DateTimeOffset(2026, 5, 10, 6, 0, 0, TimeSpan.Zero)), gpx.Points[0]);
        Assert.Null(gpx.Points[2].Elevation);
    }

    [Fact]
    public void Gpx10_NameAtRoot_AndRouteInsteadOfTrack()
    {
        var gpx = Read("""
            <gpx version="1.0" xmlns="http://www.topografix.com/GPX/1/0">
              <name>Planlanan rota</name>
              <rte><rtept lat="37.1" lon="28.1"/><rtept lat="37.2" lon="28.2"/></rte>
            </gpx>
            """);

        Assert.Equal("Planlanan rota", gpx.Name);
        Assert.Equal(2, gpx.Points.Count);
        Assert.Null(gpx.Points[0].Time);
    }

    [Fact]
    public void NoMetadataName_UsesTrackName()
    {
        var gpx = Read("""<gpx><trk><name>Sadece iz adı</name><trkseg><trkpt lat="1" lon="2"/></trkseg></trk></gpx>""");

        Assert.Equal("Sadece iz adı", gpx.Name);
    }

    [Fact]
    public void TurkishCulture_StillReadsDotDecimals()
    {
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
        try
        {
            Assert.Equal(1000.5, Read(Gpx11).Points[0].Elevation);
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Theory]
    [InlineData("bu bir xml değil", "geçerli bir GPX")]
    [InlineData("<kml><Document/></kml>", "GPX dosyası değil")]
    [InlineData("<gpx><wpt lat=\"1\" lon=\"1\"/></gpx>", "izi (track)")]
    [InlineData("<gpx><trk><trkseg><trkpt lat=\"1\" lon=\"1\"/><trkpt lat=\"abc\" lon=\"1\"/></trkseg></trk></gpx>", "2. nokta")]
    public void BrokenFiles_GiveClearMessages(string xml, string expectedMessagePart)
    {
        var e = Assert.Throws<FormatException>(() => Read(xml));
        Assert.Contains(expectedMessagePart, e.Message);
    }

    [Fact]
    public void Dtd_IsRejected_NoExternalEntities()
    {
        // XXE saldırısı: dosya, sunucudaki başka bir dosyanın içeriğini rota adına gömmeye çalışıyor.
        const string attack = """
            <?xml version="1.0"?>
            <!DOCTYPE gpx [ <!ENTITY secret SYSTEM "file:///c:/windows/win.ini"> ]>
            <gpx><metadata><name>&secret;</name></metadata><trk><trkseg><trkpt lat="1" lon="1"/></trkseg></trk></gpx>
            """;

        Assert.Throws<FormatException>(() => Read(attack));
    }

    [Fact]
    public void WhatWeExport_WeCanImport()
    {
        var trail = new Trail
        {
            Title = "Gidiş dönüş",
            Path = Geography.Factory.CreateLineString(new Coordinate[]
            {
                new CoordinateZ(28.3636, 37.2153, 661), new CoordinateZ(28.37, 37.22, 700.2),
            }),
            StartPoint = Geography.Point(37.2153, 28.3636),
            HasElevation = true
        };

        var gpx = GpxReader.Read(new MemoryStream(TrailGpxWriter.Write(trail).Content));

        Assert.Equal("Gidiş dönüş", gpx.Name);
        Assert.Equal([new TrackPointDto(37.2153, 28.3636, 661), new TrackPointDto(37.22, 28.37, 700.2)],
            gpx.Points.Select(p => p with { Time = null }));
    }
}

public class TrailImportHelpersTests
{
    private static readonly DateTime Now = new(2026, 12, 16, 12, 0, 0, DateTimeKind.Utc);

    private static TrackPointDto At(DateTimeOffset? time) => new(37, 28, null, time);

    [Fact]
    public void WalkedAt_IsEarliestPointTime()
    {
        var start = new DateTimeOffset(2025, 8, 1, 7, 30, 0, TimeSpan.FromHours(3)); // İstanbul saati
        var date = TrailService.WalkedAtUtc([At(start.AddHours(2)), At(start), At(null)], Now);

        Assert.Equal(new DateTime(2025, 8, 1, 4, 30, 0, DateTimeKind.Utc), date);
        Assert.Equal(DateTimeKind.Utc, date.Kind);
    }

    [Fact]
    public void WalkedAt_NoTimesOrFuture_IsNow()
    {
        Assert.Equal(Now, TrailService.WalkedAtUtc([At(null), At(null)], Now));
        Assert.Equal(Now, TrailService.WalkedAtUtc([At(new DateTimeOffset(Now.AddDays(3)))], Now));
    }

    [Fact]
    public void Thin_KeepsFirstAndLast_AndRespectsMax()
    {
        var points = Enumerable.Range(0, 1001).Select(i => new TrackPointDto(i, 0)).ToList();

        var thinned = TrailService.Thin(points, 100);

        Assert.Equal(100, thinned.Count);
        Assert.Equal(0, thinned[0].Latitude);
        Assert.Equal(1000, thinned[^1].Latitude);
        Assert.Same(points, TrailService.Thin(points, 5000)); // sınırın altındaysa dokunulmaz
    }
}
