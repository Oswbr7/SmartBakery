namespace SmartBakery.Infrastructure.MachineLearning;

/// <summary>
/// Configuración de la conexión con el ML Service (sección "MachineLearning").
/// El BaseUrl y la ApiKey se configuran por ambiente (env vars / user-secrets).
/// </summary>
public sealed record MachineLearningOptions
{
    public const string SectionName = "MachineLearning";

    public required string BaseUrl { get; init; }
    public string ApiKey { get; init; } = string.Empty;
    public int TimeoutSeconds { get; init; } = 120;
}
