using Patika.Application.Trails;

namespace Patika.Application.Tests;

public class CreateTrailValidatorTests
{
    private static CreateTrailRequest Valid(string title = "Gökova sahil", params TrackPointDto[] points) =>
        new(title, null, null, true, points.Length > 0 ? points : [new(37.0, 28.0), new(37.01, 28.0)]);

    [Fact]
    public void ValidRequest_HasNoErrors()
    {
        Assert.Empty(CreateTrailValidator.Validate(Valid()));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void EmptyTitle_IsRejected(string title)
    {
        Assert.Contains("title", CreateTrailValidator.Validate(Valid(title)).Keys);
    }

    [Fact]
    public void SinglePoint_IsRejected()
    {
        var errors = CreateTrailValidator.Validate(Valid("Tek nokta", new TrackPointDto(37.0, 28.0)));

        Assert.Contains("points", errors.Keys);
    }

    [Fact]
    public void LatitudeOutOfRange_IsRejectedWithIndex()
    {
        var errors = CreateTrailValidator.Validate(
            Valid("Hatalı", new TrackPointDto(37.0, 28.0), new TrackPointDto(95.0, 28.0)));

        Assert.StartsWith("1.", errors["points"][0]);
    }
}
