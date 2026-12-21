using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Patika.Application.Abstractions;
using Patika.Domain.Entities;

namespace Patika.Infrastructure.Auth;

/// <summary>
/// JWT = imzalı bir "kimlik kartı". İçinde kullanıcının id'si ve adı yazar; sunucu imzaya
/// bakarak kartın sahte olmadığını anlar. Böylece her istekte veritabanına sormaya gerek kalmaz.
/// </summary>
public sealed class JwtTokenService(IOptions<JwtOptions> options, TimeProvider clock) : ITokenService
{
    private readonly JwtOptions _options = options.Value;

    public AccessToken CreateFor(User user)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var expires = now.AddDays(_options.ExpiresDays);

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _options.Issuer,
            Audience = _options.Audience,
            IssuedAt = now,
            NotBefore = now,
            Expires = expires,
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.UniqueName, user.UserName),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
                // Şifre değişince bu numara eskir ve token reddedilir (bkz. Program.cs OnTokenValidated).
                new Claim(ITokenService.VersionClaim, user.TokenVersion.ToString(), ClaimValueTypes.Integer32),
            ]),
            SigningCredentials = new SigningCredentials(CreateSigningKey(_options), SecurityAlgorithms.HmacSha256)
        };

        return new AccessToken(new JsonWebTokenHandler().CreateToken(descriptor), expires);
    }

    public static SymmetricSecurityKey CreateSigningKey(JwtOptions options) =>
        new(Encoding.UTF8.GetBytes(options.SigningKey));
}
