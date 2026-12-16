using Microsoft.IdentityModel.JsonWebTokens;
using Patika.Application.Abstractions;

namespace Patika.Api.Services;

/// <summary>İsteğin JWT'sindeki "sub" (kullanıcı id) alanını okur. Token yoksa null.</summary>
public sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public Guid? UserId =>
        Guid.TryParse(accessor.HttpContext?.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var id)
            ? id
            : null;
}
