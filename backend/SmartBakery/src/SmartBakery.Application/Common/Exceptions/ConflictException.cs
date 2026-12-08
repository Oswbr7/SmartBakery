namespace SmartBakery.Application.Common.Exceptions;

/// <summary>
/// El recurso ya existe o entra en conflicto con el estado actual
/// (ej. email o username duplicado). El middleware global la convierte
/// en una respuesta 409.
/// </summary>
public sealed class ConflictException(string message) : Exception(message);
