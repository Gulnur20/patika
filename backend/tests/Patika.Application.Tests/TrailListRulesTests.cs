using Patika.Application.Lists;

namespace Patika.Application.Tests;

public class TrailListRulesTests
{
    [Theory]
    [InlineData("Yaz rotaları", null, true)]
    [InlineData("  ", null, false)]
    [InlineData("Ad", "  ", true)]
    public void Validate_TitleRequired(string title, string? description, bool valid) =>
        Assert.Equal(valid, TrailListRules.Validate(new SaveTrailListRequest(title, description, true)).Count == 0);

    [Fact]
    public void Validate_RejectsTooLongTitleAndDescription()
    {
        var errors = TrailListRules.Validate(new SaveTrailListRequest(
            new string('a', TrailListRules.MaxTitleLength + 1), new string('b', TrailListRules.MaxDescriptionLength + 1), true));
        Assert.Contains("title", errors.Keys);
        Assert.Contains("description", errors.Keys);
    }

    [Fact]
    public void Clean_TrimsAndTurnsBlankIntoNull()
    {
        Assert.Equal("Ad", TrailListRules.Clean("  Ad "));
        Assert.Null(TrailListRules.Clean("   "));
        Assert.Null(TrailListRules.Clean(null));
    }
}
