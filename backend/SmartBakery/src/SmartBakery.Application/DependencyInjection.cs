using System.Reflection;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SmartBakery.Application.Common.Behaviors;

namespace SmartBakery.Application;

/// <summary>
/// Registra todos los servicios de Application: MediatR (CQRS), los
/// validators de FluentValidation y los pipeline behaviors. La API solo
/// llama a AddApplication() sin conocer estos detalles.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = Assembly.GetExecutingAssembly();

        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(assembly));
        services.AddValidatorsFromAssembly(assembly);

        // El orden importa: primero validar, luego loguear, luego el handler.
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(LoggingBehavior<,>));

        return services;
    }
}
