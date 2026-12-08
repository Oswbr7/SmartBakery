namespace SmartBakery.Application.Common.Exceptions;

/// <summary>
/// Se lanza cuando un caso de uso referencia una entidad que no existe.
/// El middleware global la convierte en una respuesta 404.
/// </summary>
public sealed class NotFoundException(string resourceName, object key)
    : Exception($"{resourceName} with id '{key}' was not found.")
{
    public string ResourceName { get; } = resourceName;
    public object Key { get; } = key;
}
