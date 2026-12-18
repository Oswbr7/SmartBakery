using SmartBakery.Domain.Entities;

namespace SmartBakery.Application.Common.Interfaces;

public sealed record TokenResult(string AccessToken, DateTime ExpiresAt);

/// <summary>
/// Generación de tokens JWT. La implementación (firma, claims, expiración)
/// vive en Infrastructure.
/// </summary>
public interface ITokenService
{
    TokenResult GenerateToken(User user, string roleName);

    /// <summary>Genera un token opaco aleatorio de alta entropía (256 bits).</summary>
    string GenerateRefreshToken();

    /// <summary>Hash SHA-256 en hexadecimal para almacenar el refresh token sin texto plano.</summary>
    string HashRefreshToken(string token);
}
