using FluentValidation.Results;

namespace SmartBakery.Application.Common.Exceptions;

/// <summary>
/// Se lanza cuando un request no pasa las reglas de FluentValidation.
/// El middleware global la convierte en una respuesta 400 con el detalle
/// de errores por campo. No confundir con FluentValidation.ValidationException.
/// </summary>
public sealed class ValidationException : Exception
{
    public ValidationException(IEnumerable<ValidationFailure> failures)
        : base("One or more validation errors occurred.")
    {
        Errors = failures
            .GroupBy(f => f.PropertyName)
            .ToDictionary(g => g.Key, g => g.Select(f => f.ErrorMessage).ToArray());
    }

    /// <summary>Errores agrupados por nombre de propiedad.</summary>
    public IReadOnlyDictionary<string, string[]> Errors { get; }
}
