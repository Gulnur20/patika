using Patika.Application.LongTrails;
using Patika.Application.Osm;
using Patika.Domain.Enums;

namespace Patika.Application.Tests;

public class LongTrailGrouperTests
{
    private static OsmStageRow Row(string title, long osmId = 1, int stage = 1, double km = 12) =>
        new(Guid.NewGuid(), osmId, stage, title, Difficulty.Moderate, km * 1000, 300, true, 240);

    [Fact]
    public void SplitRoute_IsOneLongTrail_InStageOrder()
    {
        var rows = new[] { Row("Likya Yolu (3/3)", stage: 3), Row("Likya Yolu (1/3)", stage: 1), Row("Likya Yolu (2/3)", stage: 2) };

        var trail = Assert.Single(LongTrailGrouper.Group(rows));

        Assert.Equal("likya-yolu", trail.Trail.Key);
        Assert.Equal("Likya Yolu", trail.Trail.Name);
        Assert.Equal([1, 2, 3], trail.Stages.Select(s => s.Number));
        Assert.Equal(["Likya Yolu (1/3)", "Likya Yolu (2/3)", "Likya Yolu (3/3)"], trail.Stages.Select(s => s.Title));
        Assert.All(trail.Stages, s => Assert.Null(s.Part)); // sıra numarası yeterli
        Assert.Equal(36_000, trail.Trail.DistanceMeters);
    }

    [Fact]
    public void EfelerStages_AreGrouped_AndASplitStageCountsOnce()
    {
        var first = Row("Efeler Yolu 1. etap: Kavaklıdere – Nazarköy", osmId: 10);
        var secondA = Row("Efeler Yolu 2. etap: Nazarköy – Yukarıkızılca (1/2)", osmId: 9, stage: 1);
        var secondB = Row("Efeler Yolu 2. etap: Nazarköy – Yukarıkızılca (2/2)", osmId: 9, stage: 2);
        var tenth = Row("Efeler Yolu 10. etap: Gölcük – Birgi", osmId: 8);
        var alternative = Row("Efeler Yolu: Gölcük – Bozdağ", osmId: 7);
        var walked = new Dictionary<Guid, DateTime> { [first.Id] = DateTime.UtcNow, [secondA.Id] = DateTime.UtcNow };

        var trail = Assert.Single(LongTrailGrouper.Group([tenth, secondB, alternative, first, secondA], walked));

        Assert.Equal([1, 2, 2, 10], trail.Stages.Select(s => s.Number));
        Assert.Equal("Kavaklıdere – Nazarköy", trail.Stages[0].Label);
        Assert.Equal(["1/2", "2/2"], trail.Stages.Skip(1).Take(2).Select(s => s.Part));
        Assert.Equal(3, trail.Trail.StageCount);
        Assert.Equal(1, trail.Trail.WalkedStageCount); // 2. etabın sadece yarısı yüründü
        Assert.Equal(24_000, trail.Trail.WalkedDistanceMeters);
    }

    [Fact]
    public void SultansTrail_IsGroupedByCode_ButOtherCodesAreNot()
    {
        var trail = Assert.Single(LongTrailGrouper.Group(
        [
            Row("ST603 Süloglu - Kiklareli (1/2)", 3, 1), Row("ST603 Süloglu - Kiklareli (2/2)", 3, 2),
            Row("ST601 Edirne - Ortakçi", 5), Row("ST602 Ortakçi - Süloglu", 4), Row("ST722 Dikaia - Edirne", 6),
        ]));

        Assert.Equal("sultans-trail", trail.Trail.Key);
        Assert.Equal([1, 2, 3, 3], trail.Stages.Select(s => s.Number));
    }

    [Fact]
    public void ShortOrSingleRoutes_AreNotLongTrails()
    {
        Assert.Empty(LongTrailGrouper.Group(
        [
            Row("Kısa (1/3)", 1, 1, 5), Row("Kısa (2/3)", 1, 2, 5), Row("Kısa (3/3)", 1, 3, 5), // 15 km
            Row("İki etap (1/2)", 2, 1, 20), Row("İki etap (2/2)", 2, 2, 20),
            Row("Beycik B1", 3, 1, 40),
        ]));
    }

    [Theory]
    [InlineData("İç Karia Yolu", "ic-karia-yolu")]
    [InlineData("Karia Yolu - Datça Yarımadası", "karia-yolu-datca-yarimadasi")]
    [InlineData("Hoşgörü Yolu", "hosgoru-yolu")]
    public void Key_IsPlainAscii(string name, string key) => Assert.Equal(key, LongTrailGrouper.KeyOf(name));

    [Fact]
    public void StageNameWrittenByTheImporter_IsRecognised()
    {
        // Ad OsmTrailMapper'da yazılıyor, burada okunuyor: biri değişirse bu test kırılsın.
        var route = new OsmRoute(1, new Dictionary<string, string>
        {
            ["from"] = "Birgi", ["to"] = "Bozdağ", ["stage"] = "11", ["website"] = "https://www.efeleryolu.com/"
        }, OsmSamples.Good().Ways);
        var title = OsmTrailMapper.Map(route, Guid.NewGuid(), DateTime.UtcNow).Trails[0].Title;

        var trail = Assert.Single(LongTrailGrouper.Group([Row(title), Row("Efeler Yolu 1. etap: A – B"), Row("Efeler Yolu 2. etap: B – C")]));
        Assert.Equal(11, trail.Stages[^1].Number);
        Assert.Equal("Birgi – Bozdağ", trail.Stages[^1].Label);
    }
}
