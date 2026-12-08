using Xunit;

namespace SmartBakery.IntegrationTests;

/// <summary>
/// Todas las clases de tests que usan AuthApiFactory deben pertenecer a esta
/// colección: comparten UNA instancia del factory (una sola migración de la
/// base de datos de tests) y xUnit no las ejecuta en paralelo entre sí.
/// Sin esto, dos factories migraban la misma base a la vez y la carrera
/// de DDL hacía fallar las migraciones de forma intermitente.
/// </summary>
[CollectionDefinition(Name)]
public sealed class IntegrationTestCollection : ICollectionFixture<AuthApiFactory>
{
    public const string Name = "Integration";
}
