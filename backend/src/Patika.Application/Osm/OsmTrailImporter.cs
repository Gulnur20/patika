using Patika.Application.Abstractions;
using Patika.Domain.Entities;

namespace Patika.Application.Osm;

public interface IOsmTrailImporter
{
    /// <summary>Verilen OSM rotalarını ekler; daha önce eklenmiş olanları atlar. Tekrar çalıştırmak güvenli.</summary>
    Task<OsmImportResult> ImportAsync(IReadOnlyList<OsmRoute> routes, CancellationToken ct = default);
}

/// <summary>
/// "Soğuk başlangıç" çözümü: uygulamayı ilk açan kişi boş bir harita görmesin diye
/// OpenStreetMap'teki gerçek yürüyüş rotalarını veritabanına ekler.
/// Rotalar "OpenStreetMap" adlı bir sistem kullanıcısına ait görünür (lisans gereği kaynak belirtilir).
/// </summary>
public sealed class OsmTrailImporter(
    IOsmTrailStore store,
    IUserRepository users,
    IPasswordHasher hasher,
    TimeProvider clock) : IOsmTrailImporter
{
    public const string OwnerUserName = "OpenStreetMap";
    public const string OwnerEmail = "osm@patika.local";

    public async Task<OsmImportResult> ImportAsync(IReadOnlyList<OsmRoute> routes, CancellationToken ct = default)
    {
        // Aynı rota bir listede iki kez gelebilir (komşu alanlardan aktarırken); birini al.
        var unique = routes.DistinctBy(r => r.Id).ToList();
        var existing = await store.GetExistingOsmIdsAsync(unique.Select(r => r.Id).ToList(), ct);
        var owner = await GetOrCreateOwnerAsync(ct);
        var now = clock.GetUtcNow().UtcDateTime;

        var toAdd = new List<Trail>();
        var imported = 0;
        var skipped = new Dictionary<string, int>();
        foreach (var route in unique.Where(r => !existing.Contains(r.Id)))
        {
            var result = OsmTrailMapper.Map(route, owner.Id, now);
            if (result.Trails.Count > 0)
            {
                toAdd.AddRange(result.Trails);
                imported++;
            }
            else skipped[result.SkipReason!] = skipped.GetValueOrDefault(result.SkipReason!) + 1;
        }

        if (toAdd.Count > 0)
            await store.AddRangeAsync(toAdd, ct);

        return new OsmImportResult(unique.Count, imported, toAdd.Count, existing.Count, skipped);
    }

    private async Task<User> GetOrCreateOwnerAsync(CancellationToken ct)
    {
        if (await users.FindByLoginAsync(User.Normalize(OwnerUserName), ct) is { } found)
        {
            // Biri bu adı kendine almışsa rotaları ona bağlamayalım.
            if (found.NormalizedEmail != User.Normalize(OwnerEmail))
                throw new InvalidOperationException($"'{OwnerUserName}' kullanıcı adı gerçek bir kullanıcıya ait; aktarım durduruldu.");
            return found;
        }

        var owner = new User
        {
            Id = Guid.NewGuid(),
            UserName = OwnerUserName,
            NormalizedUserName = User.Normalize(OwnerUserName),
            Email = OwnerEmail,
            NormalizedEmail = User.Normalize(OwnerEmail),
            // Kimsenin bilmediği rastgele bir şifre: bu hesapla giriş yapılamaz.
            PasswordHash = hasher.Hash(Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32))),
            CreatedAt = clock.GetUtcNow().UtcDateTime
        };
        await users.AddAsync(owner, ct);
        return owner;
    }
}
