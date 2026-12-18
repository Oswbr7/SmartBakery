using SmartBakery.Domain.Common;

namespace SmartBakery.Domain.Entities;

/// <summary>
/// Sesión de larga duración (7 días). Se guarda el hash SHA-256 del token,
/// nunca el valor en claro. Al refrescar se revoca y rota por uno nuevo.
/// </summary>
public sealed class RefreshToken : Entity, IHasCreatedAt
{
    public const int TokenHashLength = 64;

    public Guid UserId { get; private set; }
    public User User { get; private set; } = null!;

    public string TokenHash { get; private set; } = string.Empty;
    public DateTime ExpiresAt { get; private set; }
    public DateTime? RevokedAt { get; private set; }
    public string? ReplacedByTokenHash { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private RefreshToken() { }

    public static RefreshToken Create(Guid userId, string tokenHash, DateTime expiresAt)
    {
        return new RefreshToken
        {
            UserId = Guard.AgainstEmpty(userId, nameof(UserId)),
            TokenHash = Guard.AgainstNullOrWhiteSpace(tokenHash, nameof(TokenHash), TokenHashLength),
            ExpiresAt = Guard.AgainstNonUtc(expiresAt, nameof(ExpiresAt))
        };
    }

    public bool IsActiveAt(DateTime now) => RevokedAt is null && ExpiresAt > now;

    public void Revoke(DateTime revokedAt, string? replacedByTokenHash = null)
    {
        RevokedAt = Guard.AgainstNonUtc(revokedAt, nameof(RevokedAt));
        ReplacedByTokenHash = replacedByTokenHash;
    }
}
