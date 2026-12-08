using FluentValidation;
using MediatR;
using SmartBakery.Application.Common.Exceptions;
using ValidationException = SmartBakery.Application.Common.Exceptions.ValidationException;

namespace SmartBakery.Application.Common.Behaviors;

/// <summary>
/// Pipeline de MediatR que ejecuta todos los IValidator&lt;TRequest&gt; registrados
/// ANTES de llegar al handler. Si hay errores lanza ValidationException y el
/// handler nunca se ejecuta. Así ningún caso de uso recibe datos inválidos.
/// </summary>
public sealed class ValidationBehavior<TRequest, TResponse>(IEnumerable<IValidator<TRequest>> validators)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (!validators.Any())
            return await next(cancellationToken);

        var context = new ValidationContext<TRequest>(request);

        var failures = (await Task.WhenAll(validators.Select(v => v.ValidateAsync(context, cancellationToken))))
            .SelectMany(result => result.Errors)
            .Where(failure => failure is not null)
            .ToList();

        if (failures.Count > 0)
            throw new ValidationException(failures);

        return await next(cancellationToken);
    }
}
