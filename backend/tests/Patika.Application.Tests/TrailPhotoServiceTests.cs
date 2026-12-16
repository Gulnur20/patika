using Patika.Application.Photos;

namespace Patika.Application.Tests;

public class TrailPhotoServiceTests
{
    private static readonly DateTime Now = new(2026, 12, 16, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void TakenAt_IsConvertedToUtc()
    {
        var takenAt = new DateTimeOffset(2026, 7, 20, 8, 15, 0, TimeSpan.FromHours(3));

        Assert.Equal(new DateTime(2026, 7, 20, 5, 15, 0, DateTimeKind.Utc), TrailPhotoService.PlausibleTakenAt(takenAt, Now));
    }

    [Theory]
    [InlineData("2027-01-01T00:00:00Z")] // telefonun saati ileride
    [InlineData("1980-01-01T00:00:00Z")] // bazı kameraların varsayılan tarihi
    public void ImplausibleTakenAt_BecomesUnknown(string takenAt)
    {
        Assert.Null(TrailPhotoService.PlausibleTakenAt(DateTimeOffset.Parse(takenAt), Now));
    }

    [Fact]
    public void MissingTakenAt_StaysUnknown()
    {
        Assert.Null(TrailPhotoService.PlausibleTakenAt(null, Now));
    }
}
