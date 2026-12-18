using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Infrastructure.Authentication;
using SmartBakery.Infrastructure.MachineLearning;
using SmartBakery.Infrastructure.Persistence;
using SmartBakery.Infrastructure.Persistence.Interceptors;
using SmartBakery.Infrastructure.Repositories;

namespace SmartBakery.Infrastructure;

/// <summary>
/// Registra todos los servicios de Infrastructure. La API solo llama a
/// AddInfrastructure() y no necesita conocer EF Core ni Npgsql.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string connectionString,
        JwtOptions jwtOptions,
        MachineLearningOptions mlOptions)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        ArgumentNullException.ThrowIfNull(jwtOptions);
        ArgumentNullException.ThrowIfNull(mlOptions);

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(jwtOptions);
        services.AddSingleton(mlOptions);
        services.AddSingleton<IPasswordHasher, PasswordHasherService>();
        services.AddSingleton<ITokenService, JwtTokenService>();
        services.AddSingleton<AuditableEntityInterceptor>();

        services.AddDbContext<AppDbContext>((serviceProvider, options) => options
            .UseNpgsql(connectionString)
            // PostgreSQL usa snake_case (sale_items, unit_price). Esta convención
            // traduce automáticamente SaleItem.UnitPrice → sale_items.unit_price.
            .UseSnakeCaseNamingConvention()
            .AddInterceptors(serviceProvider.GetRequiredService<AuditableEntityInterceptor>()));

        services.AddScoped(typeof(IRepository<>), typeof(Repository<>));

        services.AddTransient<CorrelationIdHandler>();
        services.AddHttpClient<IMachineLearningClient, MachineLearningClient>(client =>
        {
            client.BaseAddress = new Uri(mlOptions.BaseUrl.TrimEnd('/'));
            client.Timeout = TimeSpan.FromSeconds(mlOptions.TimeoutSeconds);
            if (!string.IsNullOrWhiteSpace(mlOptions.ApiKey))
                client.DefaultRequestHeaders.Add("X-Api-Key", mlOptions.ApiKey);
        }).AddHttpMessageHandler<CorrelationIdHandler>();

        return services;
    }
}
