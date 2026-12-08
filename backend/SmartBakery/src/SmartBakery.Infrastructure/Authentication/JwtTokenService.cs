using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Domain.Entities;

namespace SmartBakery.Infrastructure.Authentication;

/// <summary>
/// Genera tokens JWT firmados con HMAC-SHA256. Los claims usan los nombres
/// cortos estándar ("sub", "email", "role"); Program.cs configura la
/// validación con los mismos nombres (NameClaimType/RoleClaimType).
/// </summary>
public sealed class JwtTokenService(JwtOptions options) : ITokenService
{
    public TokenResult GenerateToken(User user, string roleName)
    {
        var expiresAt = DateTime.UtcNow.AddMinutes(options.ExpirationMinutes);

        Claim[] claims =
        [
            new Claim("sub", user.Id.ToString()),
            new Claim("email", user.Email),
            new Claim("role", roleName)
        ];

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.Secret)),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: options.Issuer,
            audience: options.Audience,
            claims: claims,
            expires: expiresAt,
            signingCredentials: credentials);

        return new TokenResult(new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
    }
}
