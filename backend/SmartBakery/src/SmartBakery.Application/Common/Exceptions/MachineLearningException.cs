namespace SmartBakery.Application.Common.Exceptions;

/// <summary>
/// El ML Service no respondió, tardó demasiado o devolvió un error.
/// El middleware global la convierte en 502 Bad Gateway.
/// </summary>
public sealed class MachineLearningException(string message, Exception? inner = null)
    : Exception(message, inner);
