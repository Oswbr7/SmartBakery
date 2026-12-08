namespace SmartBakery.Infrastructure.Authentication;

/// <summary>
/// Configuración del JWT. Se enlaza desde la sección "Jwt" de la
/// configuración; el Secret NUNCA va en appsettings (user-secrets / env vars).
/// </summary>
public sealed record JwtOptions
{
    public const string SectionName = "Jwt";

    public required string Issuer { get; init; }
    public required string Audience { get; init; }
    public required string Secret { get; init; }
    public int ExpirationMinutes { get; init; } = 60;
}
