using NetTopologySuite.Geometries;
using Patika.Application.Abstractions;
using Patika.Application.Auth;
using Patika.Application.Osm;
using Patika.Domain.Entities;
using Patika.Domain.Enums;

namespace Patika.Application.Tests;

/// <summary>Test rotaları: 28.0 boylamında kuzeye giden parçalar. 0,001 derece enlem ≈ 111 m.</summary>
internal static class OsmSamples
{
    public static Coordinate[] Way(params double[] lats) => lats.Select(lat => new Coordinate(28.0, 37.0 + lat)).ToArray();

    public static OsmRoute Route(long id, IReadOnlyList<Coordinate[]> ways, params (string Key, string Value)[] tags) =>
        new(id, tags.ToDictionary(t => t.Key, t => t.Value), ways);

    /// <summary>İki parçalı, ~1,1 km, adı olan düzgün bir rota.</summary>
    public static OsmRoute Good(long id = 1, params (string, string)[] extraTags) =>
        Route(id, [Way(0, 0.003, 0.006), Way(0.006, 0.010)], [("name", $"Rota {id}"), .. extraTags]);
}

public class OsmTrailMapperTests
{
    private static readonly Guid Owner = Guid.NewGuid();
    private static readonly DateTime Now = new(2026, 12, 16, 0, 0, 0, DateTimeKind.Utc);

    private static List<double> Lats(List<Coordinate> section) => section.Select(c => Math.Round(c.Y - 37.0, 4)).ToList();

    private static void AssertMonotonic(List<double> lats) =>
        Assert.True(lats.SequenceEqual(lats.Order()) || lats.SequenceEqual(lats.OrderDescending()), string.Join(",", lats));

    [Fact]
    public void BuildSections_JoinsWaysInOrder_SharedPointOnce()
    {
        var section = Assert.Single(OsmTrailMapper.BuildSections([OsmSamples.Way(0, 0.003), OsmSamples.Way(0.003, 0.006)]));

        Assert.Equal([0, 0.003, 0.006], Lats(section));
    }

    [Fact]
    public void BuildSections_FirstWayPointsBackwards_IsTurnedAround()
    {
        // İlk parça ters çizilmiş: 0.003 → 0. İkinci parça onun BAŞINA (0.003) bağlanıyor.
        var section = Assert.Single(OsmTrailMapper.BuildSections([OsmSamples.Way(0.003, 0), OsmSamples.Way(0.003, 0.006)]));

        Assert.Equal([0, 0.003, 0.006], Lats(section));
    }

    [Fact]
    public void BuildSections_ShuffledAndReversedWays_BecomeOneLine()
    {
        var section = Assert.Single(OsmTrailMapper.BuildSections(
            [OsmSamples.Way(0.006, 0.003), OsmSamples.Way(0.010, 0.020), OsmSamples.Way(0, 0.003), OsmSamples.Way(0.010, 0.006)]));

        Assert.Equal(5, section.Count);
        AssertMonotonic(Lats(section));
    }

    [Fact]
    public void BuildSections_SmallGap_IsBridged()
    {
        // 0.006 → 0.009: ~333 m boşluk (gerçek örnek: Köyceğiz rotasında 479 m ve 236 m).
        var section = Assert.Single(OsmTrailMapper.BuildSections([OsmSamples.Way(0, 0.006), OsmSamples.Way(0.009, 0.015)]));

        Assert.Equal([0, 0.006, 0.009, 0.015], Lats(section));
    }

    [Fact]
    public void BuildSections_BigGap_StartsANewSection()
    {
        // ~555 m boşluk: köprülenmez.
        var sections = OsmTrailMapper.BuildSections([OsmSamples.Way(0, 0.005), OsmSamples.Way(0.010, 0.015)]);

        Assert.Equal(2, sections.Count);
    }

    [Fact]
    public void SplitIntoStages_LongSection_GivesRoughlyEqualConnectedStages()
    {
        // ~50 km kuzeye giden çizgi, 111 m'de bir nokta → 50/10 = 5 etap.
        var section = Enumerable.Range(0, 451).Select(i => new Coordinate(28.0, 37.0 + i * 0.001)).ToList();

        var stages = OsmTrailMapper.SplitIntoStages(section).ToList();

        Assert.Equal(5, stages.Count);
        Assert.All(stages, s => Assert.InRange(OsmTrailMapper.LengthMeters(s), 9_500, 10_500));
        for (var i = 1; i < stages.Count; i++)
            Assert.Equal(stages[i - 1][^1], stages[i][0]); // biri bittiği yerde öbürü başlar
    }

    [Fact]
    public void SplitIntoStages_ShortSection_StaysWhole()
    {
        var section = OsmSamples.Way(0, 0.05, 0.1).ToList(); // ~11 km

        Assert.Single(OsmTrailMapper.SplitIntoStages(section));
    }

    [Fact]
    public void Map_GoodRoute_BecomesOnePublicTrailWithoutElevation()
    {
        var trail = Assert.Single(OsmTrailMapper.Map(OsmSamples.Good(42), Owner, Now).Trails);

        Assert.Equal(42, trail.OsmId);
        Assert.Equal(1, trail.OsmStage);
        Assert.Equal("Rota 42", trail.Title);
        Assert.Equal(Owner, trail.UserId);
        Assert.True(trail.IsPublic);
        Assert.False(trail.HasElevation);
        Assert.Null(trail.DurationSeconds);
        Assert.InRange(trail.DistanceMeters, 1100, 1125);
        Assert.Equal(37.0, trail.StartPoint.Y, 6);
        Assert.Contains("OpenStreetMap", trail.Description);
    }

    [Fact]
    public void Map_LongRoute_BecomesNumberedStages()
    {
        // ~22 km → 22/10 ≈ 2,2 → 2 etap, her biri ~11 km.
        var way = Enumerable.Range(0, 199).Select(i => new Coordinate(28.0, 37.0 + i * 0.001)).ToArray();

        var trails = OsmTrailMapper.Map(OsmSamples.Route(5, [way], ("name", "Karia Yolu")), Owner, Now).Trails;

        Assert.Equal(["Karia Yolu (1/2)", "Karia Yolu (2/2)"], trails.Select(t => t.Title));
        Assert.Equal([1, 2], trails.Select(t => t.OsmStage!.Value));
        Assert.All(trails, t => Assert.Equal(5, t.OsmId));
        Assert.Contains("1. etabı (toplam 2 etap)", trails[0].Description);
        Assert.NotEqual(trails[0].StartPoint.Y, trails[1].StartPoint.Y); // ayrı yerlerden başlıyorlar
    }

    [Fact]
    public void Map_PrefersTurkishName_ThenName_ThenEnglish_ThenRef()
    {
        var ways = OsmSamples.Good().Ways;
        string Title(params (string, string)[] tags) => OsmTrailMapper.Map(OsmSamples.Route(1, ways, tags), Owner, Now).Trails[0].Title;

        Assert.Equal("Kelebekler", Title(("name", "Butterflies"), ("name:tr", "Kelebekler")));
        // Gerçek örnek: Köyceğiz kıyı rotasının sadece İngilizce adı var.
        Assert.Equal("Köyceğiz Coastal Route", Title(("name:en", "Köyceğiz Coastal Route"), ("ref", "K1")));
        Assert.Equal("D-12", Title(("ref", "D-12")));
    }

    [Fact]
    public void Map_FromTo_BecomesDescription()
    {
        var route = OsmSamples.Good(1, ("from", "Faralya"), ("to", "Kabak"));

        Assert.StartsWith("Faralya → Kabak", OsmTrailMapper.Map(route, Owner, Now).Trails[0].Description);
    }

    [Theory]
    [InlineData("hiking", Difficulty.Easy)]
    [InlineData("mountain_hiking", Difficulty.Moderate)]
    [InlineData("demanding_mountain_hiking", Difficulty.Hard)]
    [InlineData("alpine_hiking", Difficulty.Hard)]
    public void Map_SacScale_SetsDifficulty(string sacScale, Difficulty expected)
    {
        Assert.Equal(expected, OsmTrailMapper.Map(OsmSamples.Good(1, ("sac_scale", sacScale)), Owner, Now).Trails[0].Difficulty);
    }

    [Fact]
    public void Map_WithoutSacScale_SuggestsFromDistance()
    {
        Assert.Equal(Difficulty.Easy, OsmTrailMapper.Map(OsmSamples.Good(), Owner, Now).Trails[0].Difficulty); // ~1 km
    }

    [Fact]
    public void Map_SkipsUnnamedEmptyAndTooShortRoutes()
    {
        Assert.Equal(OsmTrailMapper.SkipReason.NoName,
            OsmTrailMapper.Map(OsmSamples.Route(1, OsmSamples.Good().Ways), Owner, Now).SkipReason);
        Assert.Equal(OsmTrailMapper.SkipReason.TooShort,
            OsmTrailMapper.Map(OsmSamples.Route(1, [OsmSamples.Way(0, 0.002)], ("name", "Kısa")), Owner, Now).SkipReason);
        Assert.Equal(OsmTrailMapper.SkipReason.NoGeometry,
            OsmTrailMapper.Map(OsmSamples.Route(1, [], ("name", "Boş")), Owner, Now).SkipReason);
    }

    [Fact]
    public void Map_NamesUnnamedRoutesFromTheirEnds()
    {
        static string Title(params (string, string)[] tags) =>
            OsmTrailMapper.Map(OsmSamples.Route(1, OsmSamples.Good().Ways, tags), Owner, Now).Trails[0].Title;

        Assert.StartsWith("Kirme – Kabak", Title(("from", "Kirme"), ("to", "Kabak")));
        Assert.StartsWith("Efeler Yolu 1. etap: Kavaklıdere – Nazarköy", Title(
            ("from", "Kavaklıdere"), ("to", "Nazarköy"), ("stage", "1"), ("website", "https://www.efeleryolu.com/")));
        Assert.StartsWith("Efeler Yolu: Gölcük – Bozdağ", Title(
            ("from", "Gölcük"), ("to", "Bozdağ"), ("website", "https://www.efeleryolu.com/")));
        Assert.StartsWith("Kıyı Yolu", Title(("name", "Kıyı Yolu"), ("from", "A"), ("to", "B")));
    }
}

public class OsmTrailImporterTests
{
    private sealed class FakeStore : IOsmTrailStore
    {
        public List<Trail> Saved { get; } = [];
        public Task<HashSet<long>> GetExistingOsmIdsAsync(IReadOnlyCollection<long> ids, CancellationToken ct = default) =>
            Task.FromResult(Saved.Where(t => ids.Contains(t.OsmId!.Value)).Select(t => t.OsmId!.Value).ToHashSet());
        public Task AddRangeAsync(IReadOnlyCollection<Trail> trails, CancellationToken ct = default)
        {
            Saved.AddRange(trails);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeUsers : IUserRepository
    {
        public List<User> All { get; } = [];
        public Task<bool> UserNameExistsAsync(string n, CancellationToken ct = default) => Task.FromResult(All.Any(u => u.NormalizedUserName == n));
        public Task<bool> EmailExistsAsync(string n, CancellationToken ct = default) => Task.FromResult(All.Any(u => u.NormalizedEmail == n));
        public Task<User?> FindByLoginAsync(string n, CancellationToken ct = default) =>
            Task.FromResult(All.FirstOrDefault(u => u.NormalizedUserName == n || u.NormalizedEmail == n));
        public Task<User?> GetByIdAsync(Guid id, CancellationToken ct = default) => Task.FromResult(All.FirstOrDefault(u => u.Id == id));
        public Task AddAsync(User user, CancellationToken ct = default) { All.Add(user); return Task.CompletedTask; }
        public Task<int?> GetTokenVersionAsync(Guid id, CancellationToken ct = default) => Task.FromResult(All.FirstOrDefault(u => u.Id == id)?.TokenVersion);
        public Task ConfirmEmailAsync(Guid id, DateTime at, CancellationToken ct = default)
        {
            if (All.FirstOrDefault(u => u.Id == id) is { EmailConfirmedAt: null } u) u.EmailConfirmedAt = at;
            return Task.CompletedTask;
        }
        public Task<User?> ResetPasswordAsync(Guid id, string hash, DateTime at, CancellationToken ct = default)
        {
            var u = All.FirstOrDefault(x => x.Id == id);
            if (u is not null) { u.PasswordHash = hash; u.TokenVersion++; u.EmailConfirmedAt ??= at; }
            return Task.FromResult(u);
        }
        public Task<bool> DeleteAsync(Guid id, CancellationToken ct = default) => Task.FromResult(All.RemoveAll(u => u.Id == id) > 0);
    }

    private sealed class FakeHasher : IPasswordHasher
    {
        public string Hash(string password) => "hashed";
        public bool Verify(string hash, string password) => false;
    }

    private static (OsmTrailImporter importer, FakeStore store, FakeUsers users) Create()
    {
        var store = new FakeStore();
        var users = new FakeUsers();
        return (new OsmTrailImporter(store, users, new FakeHasher(), TimeProvider.System), store, users);
    }

    [Fact]
    public async Task Import_AddsGoodRoutes_CountsSkippedOnes_ByReason()
    {
        var (importer, store, _) = Create();

        var result = await importer.ImportAsync(
        [
            OsmSamples.Good(1),
            OsmSamples.Good(2),
            OsmSamples.Route(3, OsmSamples.Good().Ways), // adsız
        ]);

        Assert.Equal(new[] { 1L, 2L }, store.Saved.Select(t => t.OsmId!.Value).Order());
        Assert.Equal(3, result.Found);
        Assert.Equal(2, result.Imported);
        Assert.Equal(1, result.Skipped[OsmTrailMapper.SkipReason.NoName]);
    }

    [Fact]
    public async Task Import_Twice_DoesNotDuplicate_AndReusesOwner()
    {
        var (importer, store, users) = Create();

        await importer.ImportAsync([OsmSamples.Good(1)]);
        var second = await importer.ImportAsync([OsmSamples.Good(1), OsmSamples.Good(2)]);

        Assert.Equal(1, second.AlreadyExisting);
        Assert.Equal(1, second.Imported);
        Assert.Equal(2, store.Saved.Count);
        var owner = Assert.Single(users.All);
        Assert.Equal(OsmTrailImporter.OwnerUserName, owner.UserName);
        Assert.All(store.Saved, t => Assert.Equal(owner.Id, t.UserId));
    }

    [Fact]
    public async Task Import_SameRouteTwiceInOneList_AddsItOnce()
    {
        var (importer, store, _) = Create();

        await importer.ImportAsync([OsmSamples.Good(7), OsmSamples.Good(7)]);

        Assert.Single(store.Saved);
    }

    [Fact]
    public async Task Import_RefusesWhenARealUserOwnsTheName()
    {
        var (importer, _, users) = Create();
        users.All.Add(new User
        {
            Id = Guid.NewGuid(),
            UserName = "openstreetmap",
            NormalizedUserName = "OPENSTREETMAP",
            Email = "biri@mail.com",
            NormalizedEmail = "BIRI@MAIL.COM",
            PasswordHash = "x"
        });

        await Assert.ThrowsAsync<InvalidOperationException>(() => importer.ImportAsync([OsmSamples.Good()]));
    }

    [Fact]
    public void Register_WithReservedName_IsRejected()
    {
        Assert.Contains("userName", AuthValidator.Validate(new RegisterRequest("OpenStreetMap", "a@b.com", "12345678")).Keys);
    }
}

public class BoundingBoxTests
{
    [Fact]
    public void TryParse_ValidArea()
    {
        Assert.True(BoundingBox.TryParse(" 37.0, 28.2 ,37.4,28.6", out var box, out _));
        Assert.Equal(new BoundingBox(37.0, 28.2, 37.4, 28.6), box);
        Assert.Equal("37,28.2,37.4,28.6", box.ToString());
    }

    [Theory]
    [InlineData("37,28,37.4")]          // 3 sayı
    [InlineData("a,b,c,d")]             // sayı değil
    [InlineData("37.4,28.2,37.0,28.6")] // güney > kuzey
    [InlineData("36,27,38,29")]         // 2 derece: çok büyük
    [InlineData("95,28,96,28.5")]       // enlem dışında
    public void TryParse_InvalidArea_GivesTurkishError(string text)
    {
        Assert.False(BoundingBox.TryParse(text, out _, out var error));
        Assert.False(string.IsNullOrWhiteSpace(error));
    }
}
