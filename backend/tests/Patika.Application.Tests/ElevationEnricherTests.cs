using NetTopologySuite.Geometries;
using Patika.Application.Common;
using Patika.Application.Elevation;
using Patika.Domain.Entities;
using Patika.Domain.Enums;

namespace Patika.Application.Tests;

public class ElevationEnricherTests
{
    // Enlemde 0.0001 derece ≈ 11.1 m. Kuzeye doğru düz bir çizgi.
    private static Coordinate[] Line(int points, double stepDegrees = 0.0001) =>
        Enumerable.Range(0, points).Select(i => new Coordinate(28.0, 37.0 + i * stepDegrees)).ToArray();

    private static Trail OsmTrail(Coordinate[] coords, Difficulty difficulty = Difficulty.Easy, double distance = 5000) => new()
    {
        Title = "Test",
        Path = Geography.Factory.CreateLineString(coords),
        StartPoint = Geography.Factory.CreatePoint(coords[0]),
        DistanceMeters = distance,
        Difficulty = difficulty,
        EstimatedMinutes = 60,
        OsmId = 1,
        OsmStage = 1
    };

    [Fact]
    public void SampleIndexes_TakesFirstLastAndEvery30Meters()
    {
        // 11 nokta, ~11.1 m arayla (~111 m): 0, ~33 m'de 3, ~67 m'de 6, ~100 m'de 9, son nokta 10.
        var indexes = ElevationEnricher.SampleIndexes(Line(11), 30);

        Assert.Equal([0, 3, 6, 9, 10], indexes);
    }

    [Fact]
    public void SampleIndexes_SparseLine_TakesEveryPoint()
    {
        // Noktalar ~111 m aralıklı: hepsi sorulmalı.
        Assert.Equal([0, 1, 2, 3], ElevationEnricher.SampleIndexes(Line(4, 0.001), 30));
    }

    [Fact]
    public void Interpolate_FillsBetweenSamplesByDistance()
    {
        var coords = Line(5);
        var result = ElevationEnricher.Interpolate(coords, [0, 4], [100, 140]);

        Assert.Equal([100, 110, 120, 130, 140], result.Select(e => Math.Round(e, 6)));
    }

    [Fact]
    public void Interpolate_MissingSample_UsesNearestKnown()
    {
        var coords = Line(3);
        var result = ElevationEnricher.Interpolate(coords, [0, 1, 2], [null, 50, 60]);

        Assert.Equal([50, 50, 60], result);
    }

    [Fact]
    public void Apply_SetsZGainMinutesAndFlag()
    {
        var trail = OsmTrail(Line(4));

        ElevationEnricher.Apply(trail, [100, 150.04, 130, 400]);

        Assert.True(trail.HasElevation);
        Assert.Equal([100, 150.0, 130, 400], trail.Path.Coordinates.Select(c => c.Z)); // 0.1 m'ye yuvarlanır
        Assert.True(trail.ElevationGainMeters > 0);
        Assert.True(trail.EstimatedMinutes > 60); // yokuş süreyi uzatır
    }

    [Fact]
    public void Apply_BigClimb_RaisesDifficulty()
    {
        var trail = OsmTrail(Line(3), Difficulty.Easy, distance: 3000);

        ElevationEnricher.Apply(trail, [0, 400, 800]);

        Assert.Equal(Difficulty.Hard, trail.Difficulty);
    }

    [Fact]
    public void Apply_FlatTrail_NeverLowersDifficulty()
    {
        // sac_scale etiketinden "zor" gelmiş düz bir rota zor kalmalı.
        var trail = OsmTrail(Line(3), Difficulty.Hard, distance: 3000);

        ElevationEnricher.Apply(trail, [10, 10, 10]);

        Assert.Equal(Difficulty.Hard, trail.Difficulty);
    }

    private sealed class FakeSource(Func<Coordinate, double?> elevation) : IElevationSource
    {
        public int PointsAsked { get; private set; }

        public Task<IReadOnlyList<double?>> GetElevationsAsync(IReadOnlyList<Coordinate> points, CancellationToken ct = default)
        {
            PointsAsked += points.Count;
            return Task.FromResult<IReadOnlyList<double?>>(points.Select(elevation).ToList());
        }
    }

    private sealed class FakeStore(params Trail[] trails) : IElevationStore
    {
        public List<Trail> Updated { get; } = [];

        public Task<IReadOnlyList<Trail>> GetOsmTrailsWithoutElevationAsync(int limit, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Trail>>(trails.Take(limit).ToList());

        public Task UpdateAsync(Trail trail, CancellationToken ct = default)
        {
            Updated.Add(trail);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task Enrich_UpdatesTrailsAndSkipsTheOnesWithoutData()
    {
        var land = OsmTrail(Line(11));
        var sea = OsmTrail(Line(3).Select(c => new Coordinate(c.X + 1, c.Y)).ToArray());
        // Denizdeki rota için servis hiç değer döndürmez.
        var source = new FakeSource(c => c.X > 28.5 ? null : (c.Y - 37.0) * 100_000);
        var store = new FakeStore(land, sea);
        var reported = new List<Trail>();

        var result = await new ElevationEnricher(source, store).EnrichAsync(10, reported.Add);

        Assert.Equal(new ElevationEnrichResult(Checked: 2, Enriched: 1, NoData: 1), result);
        Assert.Equal([land], store.Updated);
        Assert.Equal([land], reported);
        Assert.True(land.HasElevation);
        Assert.False(sea.HasElevation);
        // 11 noktalı rotada 5 örnek, 22 m'lik deniz rotasında ilk ve son nokta soruldu.
        Assert.Equal(5 + 2, source.PointsAsked);
        // Sorulmayan noktalar ara değerle doldu: 0, 10, 20, ... 100 m.
        Assert.Equal(Enumerable.Range(0, 11).Select(i => i * 10.0), land.Path.Coordinates.Select(c => Math.Round(c.Z)));
    }
}
