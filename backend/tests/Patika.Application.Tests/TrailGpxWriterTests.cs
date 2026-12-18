using System.Globalization;
using System.Text;
using System.Xml.Linq;
using NetTopologySuite.Geometries;
using Patika.Application.Common;
using Patika.Application.Trails;
using Patika.Domain.Entities;

namespace Patika.Application.Tests;

public class TrailGpxWriterTests
{
    private static readonly XNamespace Gpx = "http://www.topografix.com/GPX/1/1";

    private static Trail Sample(bool hasElevation = true, long? osmId = null, string title = "Kelebekler Vadisi") => new()
    {
        Title = title,
        Description = "Şelaleye iniş",
        Path = Geography.Factory.CreateLineString(new Coordinate[]
        {
            new CoordinateZ(29.1234567, 36.5, 12.34),
            new CoordinateZ(29.13, 36.51, 250),
        }),
        StartPoint = Geography.Point(36.5, 29.1234567),
        HasElevation = hasElevation,
        OsmId = osmId,
        CreatedAt = new DateTime(2026, 12, 16, 9, 30, 0, DateTimeKind.Utc),
        User = new User { UserName = "gezgin", NormalizedUserName = "GEZGIN", Email = "g@test.com", NormalizedEmail = "G@TEST.COM", PasswordHash = "x" }
    };

    private static XDocument Parse(GpxFile file) => XDocument.Parse(Encoding.UTF8.GetString(file.Content));

    [Fact]
    public void Write_ProducesGpx11WithTrackPoints()
    {
        var doc = Parse(TrailGpxWriter.Write(Sample()));

        var root = doc.Root!;
        Assert.Equal(Gpx + "gpx", root.Name);
        Assert.Equal("1.1", root.Attribute("version")!.Value);
        Assert.Equal("Kelebekler Vadisi", root.Element(Gpx + "metadata")!.Element(Gpx + "name")!.Value);
        Assert.Equal("Şelaleye iniş", root.Element(Gpx + "metadata")!.Element(Gpx + "desc")!.Value);
        Assert.Equal("2026-12-16T09:30:00Z", root.Element(Gpx + "metadata")!.Element(Gpx + "time")!.Value);
        Assert.Equal("hiking", root.Element(Gpx + "trk")!.Element(Gpx + "type")!.Value);

        var points = doc.Descendants(Gpx + "trkpt").ToList();
        Assert.Equal(2, points.Count);
        Assert.Equal("36.5", points[0].Attribute("lat")!.Value);
        Assert.Equal("29.1234567", points[0].Attribute("lon")!.Value);
        Assert.Equal("12.3", points[0].Element(Gpx + "ele")!.Value);
    }

    [Fact]
    public void Write_TurkishCulture_StillUsesDotDecimals()
    {
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
        try
        {
            var text = Encoding.UTF8.GetString(TrailGpxWriter.Write(Sample()).Content);
            Assert.Contains("lat=\"36.51\"", text);
            Assert.DoesNotContain("36,51", text);
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public void Write_WithoutElevation_OmitsEle()
    {
        var doc = Parse(TrailGpxWriter.Write(Sample(hasElevation: false)));

        Assert.Empty(doc.Descendants(Gpx + "ele"));
    }

    [Fact]
    public void Write_WithPointTimes_AddsTimeAfterEle()
    {
        var trail = Sample();
        trail.PointTimes = [new DateTime(2026, 12, 16, 9, 30, 0, DateTimeKind.Utc), new DateTime(2026, 12, 16, 9, 45, 5, DateTimeKind.Utc)];

        var points = Parse(TrailGpxWriter.Write(trail)).Descendants(Gpx + "trkpt").ToList();

        Assert.Equal("2026-12-16T09:45:05Z", points[1].Element(Gpx + "time")!.Value);
        Assert.Equal([Gpx + "ele", Gpx + "time"], points[1].Elements().Select(e => e.Name)); // şemadaki sıra
    }

    [Fact]
    public void Write_WithoutPointTimes_OmitsPointTime()
    {
        Assert.Empty(Parse(TrailGpxWriter.Write(Sample())).Descendants(Gpx + "trkpt").Elements(Gpx + "time"));
    }

    [Fact]
    public void Write_OsmTrail_HasLicenseAndSourceLink()
    {
        var metadata = Parse(TrailGpxWriter.Write(Sample(osmId: 15740678))).Root!.Element(Gpx + "metadata")!;

        Assert.Contains("odbl", metadata.Element(Gpx + "copyright")!.Element(Gpx + "license")!.Value);
        Assert.Equal("https://www.openstreetmap.org/relation/15740678", metadata.Element(Gpx + "link")!.Attribute("href")!.Value);
    }

    [Fact]
    public void Write_SpecialCharactersInTitle_AreEscaped()
    {
        var doc = Parse(TrailGpxWriter.Write(Sample(title: "Dağ & <Vadi>")));

        Assert.Equal("Dağ & <Vadi>", doc.Root!.Element(Gpx + "trk")!.Element(Gpx + "name")!.Value);
    }

    [Theory]
    [InlineData("Karia Yolu - Muğla ve çevresi (1/11)", "karia-yolu-mugla-ve-cevresi-1-11.gpx")]
    [InlineData("Işıklı Göl, Şile", "isikli-gol-sile.gpx")]
    [InlineData("İğneada", "igneada.gpx")]
    [InlineData("🥾🥾", "rota.gpx")]
    public void FileNameFor_MakesSafeAsciiNames(string title, string expected)
    {
        Assert.Equal(expected, TrailGpxWriter.FileNameFor(title));
    }
}
