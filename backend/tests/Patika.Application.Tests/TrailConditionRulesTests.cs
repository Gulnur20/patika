using Patika.Application.Conditions;
using Patika.Domain.Entities;

namespace Patika.Application.Tests;

public class TrailConditionRulesTests
{
    [Theory]
    [InlineData(TrailConditionType.Muddy, 3)]
    [InlineData(TrailConditionType.SnowIce, 7)]
    [InlineData(TrailConditionType.NoWater, 14)]
    [InlineData(TrailConditionType.Closed, 30)]
    [InlineData(TrailConditionType.FallenTree, 30)]
    public void Lifetime_DependsOnType(TrailConditionType type, int days) =>
        Assert.Equal(TimeSpan.FromDays(days), TrailConditionRules.Lifetime(type));

    [Fact]
    public void ValidReport_NoErrors() =>
        Assert.Empty(TrailConditionRules.Validate(new ReportConditionRequest(TrailConditionType.Closed, null, 37.2, 28.3)));

    [Fact]
    public void UnknownType_IsRejected() =>
        Assert.Contains("type", TrailConditionRules.Validate(new ReportConditionRequest((TrailConditionType)99, null, null, null)).Keys);

    [Fact]
    public void LongNote_IsRejected() =>
        Assert.Contains("note", TrailConditionRules.Validate(
            new ReportConditionRequest(TrailConditionType.Muddy, new string('a', TrailConditionRules.MaxNoteLength + 1), null, null)).Keys);

    [Theory]
    [InlineData(37.2, null)]
    [InlineData(null, 28.3)]
    [InlineData(91.0, 28.3)]
    [InlineData(37.2, 181.0)]
    public void HalfOrOutOfRangeLocation_IsRejected(double? lat, double? lon) =>
        Assert.Contains("location", TrailConditionRules.Validate(new ReportConditionRequest(TrailConditionType.Muddy, null, lat, lon)).Keys);
}
