using Patika.Domain.Entities;

namespace Patika.Application.Abstractions;

/// <summary>
/// Rotaları kaydetme/okuma "sözleşmesi". Application katmanı veritabanının
/// PostgreSQL olduğunu bilmez; gerçek kodu Infrastructure yazar.
/// </summary>
public interface ITrailRepository
{
    Task AddAsync(Trail trail, CancellationToken ct = default);
    Task<Trail?> GetByIdAsync(Guid id, CancellationToken ct = default);
}
