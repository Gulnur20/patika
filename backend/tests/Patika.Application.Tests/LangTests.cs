using Patika.Application.Common;
using Patika.Application.Reviews;

namespace Patika.Application.Tests;

public class LangTests
{
    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("tr-TR", false)]
    [InlineData("en", true)]
    [InlineData("en-GB", true)]
    [InlineData("EN-us", true)]
    [InlineData("de-DE", false)] // desteklenmeyen dil: Türkçe
    [InlineData("de, en;q=0.5", true)]
    [InlineData("tr, en;q=0.9", false)]
    [InlineData("tr;q=0.4, en;q=0.8", true)]
    [InlineData("en;q=0, tr", false)] // q=0: "istemiyorum" demek
    [InlineData("en, tr", true)] // eşit öncelikte önce yazılan
    [InlineData("en;q=bozuk", true)]
    public void PrefersEnglish(string? header, bool expected) =>
        Assert.Equal(expected, Lang.PrefersEnglish(header));

    [Fact]
    public async Task Pick_FollowsTheCurrentFlow_AndDoesNotLeak()
    {
        Assert.Equal("Türkçe", Lang.Pick("Türkçe", "English"));

        await Task.Run(() =>
        {
            Lang.IsEnglish = true;
            Assert.Equal("English", Lang.Pick("Türkçe", "English"));
            Assert.Equal(["Rating must be between 1 and 5."], TrailReviewValidator.Validate(new(9, null))["rating"]);
        });

        // Başka bir akışta değiştirilen dil buraya geçmez.
        Assert.False(Lang.IsEnglish);
    }
}
