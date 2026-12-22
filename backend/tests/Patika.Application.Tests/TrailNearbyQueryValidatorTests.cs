using Patika.Application.Trails;

namespace Patika.Application.Tests;

public class TrailNearbyQueryValidatorTests
{
    private static readonly TrailNearbyQuery Valid = new(37.2153, 28.3636);

    [Fact]
    public void ValidQuery_HasNoErrors()
    {
        Assert.Empty(TrailNearbyQueryValidator.Validate(Valid));
    }

    [Fact]
    public void MissingLocation_IsRejected()
    {
        var errors = TrailNearbyQueryValidator.Validate(Valid with { Latitude = null });

        Assert.Contains("location", errors.Keys);
    }

    [Theory]
    [InlineData(91, 28)]
    [InlineData(37, -181)]
    public void LocationOutOfRange_IsRejected(double lat, double lon)
    {
        var errors = TrailNearbyQueryValidator.Validate(Valid with { Latitude = lat, Longitude = lon });

        Assert.Contains("location", errors.Keys);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(101)]
    public void RadiusOutOfRange_IsRejected(double radiusKm)
    {
        var errors = TrailNearbyQueryValidator.Validate(Valid with { RadiusKm = radiusKm });

        Assert.Contains("radiusKm", errors.Keys);
    }

    [Fact]
    public void MinLongerThanMax_IsRejected()
    {
        var errors = TrailNearbyQueryValidator.Validate(Valid with { MinLengthKm = 7, MaxLengthKm = 3 });

        Assert.Contains("lengthKm", errors.Keys);
    }

    [Fact]
    public void Normalize_ClampsPageSize()
    {
        var q = (Valid with { Page = 0, PageSize = 1000 }).Normalize();

        Assert.Equal(1, q.Page);
        Assert.Equal(TrailNearbyQuery.MaxPageSize, q.PageSize); // harita için 200
    }
}
