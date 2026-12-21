using Patika.Application.Reviews;

namespace Patika.Application.Tests;

public class TrailReviewValidatorTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    public void ValidRating_NoErrors(int rating) =>
        Assert.Empty(TrailReviewValidator.Validate(new SaveReviewRequest(rating, "Güzel")));

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    [InlineData(-3)]
    public void RatingOutOfRange_IsRejected(int rating) =>
        Assert.Contains("rating", TrailReviewValidator.Validate(new SaveReviewRequest(rating, null)).Keys);

    [Fact]
    public void LengthIsCountedAfterTrimming()
    {
        var exactly = new string('a', TrailReviewValidator.MaxTextLength);
        Assert.Empty(TrailReviewValidator.Validate(new SaveReviewRequest(3, $"  {exactly}  ")));
        Assert.Contains("text", TrailReviewValidator.Validate(new SaveReviewRequest(3, exactly + "a")).Keys);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("   ", null)]
    [InlineData("  Çamurlu  ", "Çamurlu")]
    public void Clean_TrimsAndTreatsBlankAsNoText(string? input, string? expected) =>
        Assert.Equal(expected, TrailReviewValidator.Clean(input));
}
