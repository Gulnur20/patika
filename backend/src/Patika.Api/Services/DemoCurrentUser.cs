using Patika.Application.Abstractions;
using Patika.Infrastructure.Persistence;

namespace Patika.Api.Services;

/// <summary>
/// GEÇİCİ: Giriş sistemi yokken her isteği demo kullanıcıdan gelmiş sayar.
/// Adım 9'da JWT'den kullanıcıyı okuyan gerçek sürümle değiştirilecek.
/// </summary>
public sealed class DemoCurrentUser : ICurrentUser
{
    public Guid UserId => DevDataSeeder.DemoUserId;
}
