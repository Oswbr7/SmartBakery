namespace SmartBakery.Application.Common.Exceptions;

/// <summary>
/// Credenciales inválidas o usuario sin acceso.
/// El middleware global la convierte en una respuesta 401.
/// </summary>
public sealed class UnauthorizedException(string message) : Exception(message);
