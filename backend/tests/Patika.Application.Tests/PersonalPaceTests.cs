using Patika.Application.Trails;

namespace Patika.Application.Tests;

public class PersonalPaceTests
{
    // Tahmin 60 dk; gerçek süre dakika olarak.
    private static PersonalPaceResponse Calc(params int[] actualMinutes) =>
        PersonalPace.Calculate(actualMinutes.Select(m => new PaceWalk(m * 60, 60)));

    [Fact]
    public void FewerThanThreeWalks_NoPersonalEstimate()
    {
        Assert.Equal(new PersonalPaceResponse(null, 2), Calc(60, 70));
        Assert.Null(PersonalPace.Calculate([]).Factor);
    }

    [Fact]
    public void Factor_IsMedian_SoOneLongBreakDoesNotMatter()
    {
        Assert.Equal(1.2, Calc(66, 72, 150).Factor);
        Assert.Equal(1.1, Calc(60, 66, 66, 90).Factor);
    }

    [Fact]
    public void ImpossibleRatios_AreIgnored()
    {
        // 10 dk: araba; 600 dk: kapatılması unutulmuş kayıt.
        Assert.Equal(new PersonalPaceResponse(null, 2), Calc(10, 600, 60, 60));
    }

    [Fact]
    public void VeryShortWalks_AreIgnored() =>
        Assert.Equal(0, PersonalPace.Calculate([new(300, 5), new(300, 5), new(300, 5)]).WalkCount);
}
