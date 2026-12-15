using Patika.Application.Trails;

namespace Patika.Application.Tests;

public class FillMissingElevationsTests
{
    [Fact]
    public void NoElevationAnywhere_ReturnsNull()
    {
        TrackPointDto[] points = [new(37, 28), new(37.01, 28)];

        Assert.Null(TrailService.FillMissingElevations(points));
    }

    [Fact]
    public void Gaps_AreFilledFromNearestKnownPoint()
    {
        TrackPointDto[] points =
        [
            new(37, 28),        // baştaki boşluk → ilk bilinen (50)
            new(37, 28, 50),
            new(37, 28),        // ortadaki boşluk → bir önceki (50)
            new(37, 28, 70),
            new(37, 28),        // sondaki boşluk → bir önceki (70)
        ];

        var filled = TrailService.FillMissingElevations(points);

        Assert.NotNull(filled);
        Assert.Equal([50, 50, 50, 70, 70], filled);
    }
}
