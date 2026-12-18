namespace SmartBakery.Application.Common.Interfaces;

/// <summary>
/// Expone el identificador de correlación del request en curso sin acoplar
/// Infrastructure a ASP.NET Core.
/// </summary>
public interface ICorrelationIdAccessor
{
    string? GetCorrelationId();
}
