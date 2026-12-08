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
}
