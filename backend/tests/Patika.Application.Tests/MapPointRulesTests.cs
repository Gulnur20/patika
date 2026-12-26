using Patika.Application.Points;
using Patika.Domain.Entities;

namespace Patika.Application.Tests;

public class MapPointRulesTests
{
    private static MapPoint? Map(params (string Key, string Value)[] tags) =>
        MapPointRules.Map(new OsmPoint("node/1", tags.ToDictionary(t => t.Key, t => t.Value), 37.2, 28.3));

    [Theory]
    [InlineData("amenity", "drinking_water", MapPointKind.Water)]
    [InlineData("natural", "spring", MapPointKind.Water)]
    [InlineData("tourism", "camp_site", MapPointKind.Camp)]
    [InlineData("amenity", "shelter", MapPointKind.Shelter)]
    [InlineData("tourism", "alpine_hut", MapPointKind.Shelter)]
    [InlineData("tourism", "viewpoint", MapPointKind.Viewpoint)]
    [InlineData("tourism", "picnic_site", MapPointKind.Picnic)]
    public void KnownTags_MapToKind(string key, string value, MapPointKind kind)
    {
        var point = Map((key, value))!;
        Assert.Equal(kind, point.Kind);
        Assert.Equal(28.3, point.Location.X); // X = boylam
        Assert.Equal(37.2, point.Location.Y);
    }

    [Fact]
    public void OnlyMarkedWater_IsDrinkable()
    {
        Assert.True(Map(("amenity", "drinking_water"))!.IsDrinkable);
        Assert.True(Map(("natural", "spring"), ("drinking_water", "yes"))!.IsDrinkable);
        Assert.True(Map(("amenity", "fountain"), ("drinking_water", "yes"))!.IsDrinkable);
        Assert.False(Map(("natural", "spring"))!.IsDrinkable);
    }

    [Fact]
    public void UndrinkablePrivateAndIrrelevant_AreSkipped()
    {
        Assert.Null(Map(("natural", "spring"), ("drinking_water", "no")));
        Assert.Null(Map(("amenity", "fountain"))); // süs havuzu olabilir
        Assert.Null(Map(("tourism", "camp_site"), ("access", "private")));
        Assert.Null(Map(("amenity", "shelter"), ("shelter_type", "public_transport"))); // otobüs durağı
        Assert.Null(Map(("tourism", "hotel")));
    }

    [Fact]
    public void Name_PrefersTurkish_TrimsAndShortens()
    {
        Assert.Equal("Ali Çeşmesi", Map(("natural", "spring"), ("name", "Ali Spring"), ("name:tr", " Ali Çeşmesi "))!.Name);
        Assert.Null(Map(("natural", "spring"), ("name", " "))!.Name);
        Assert.Equal(MapPointRules.MaxNameLength, Map(("natural", "spring"), ("name", new string('a', 300)))!.Name!.Length);
    }
}
