using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using SmartBakery.API.Middleware;
using SmartBakery.Application;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Infrastructure;
using SmartBakery.Infrastructure.Authentication;
using SmartBakery.Infrastructure.MachineLearning;
using SmartBakery.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

// La cadena de conexión NO está en appsettings.json: vive en user-secrets
// (desarrollo) o en variables de entorno (otros ambientes).
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Connection string 'DefaultConnection' is not configured. " +
        "Run: dotnet user-secrets set \"ConnectionStrings:DefaultConnection\" \"<connection string>\" --project src/SmartBakery.API");
}

// El secreto JWT tampoco está en appsettings: user-secrets (desarrollo)
// o variable de entorno Jwt__Secret (otros ambientes).
var jwtOptions = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>();
if (jwtOptions is null || string.IsNullOrWhiteSpace(jwtOptions.Secret) || jwtOptions.Secret.Length < 32)
{
    throw new InvalidOperationException(
        "Jwt:Secret is not configured or is shorter than 32 characters. " +
        "Run: dotnet user-secrets set \"Jwt:Secret\" \"<random-secret-of-at-least-32-chars>\" --project src/SmartBakery.API");
}

var mlOptions = builder.Configuration.GetSection(MachineLearningOptions.SectionName).Get<MachineLearningOptions>()
    ?? new MachineLearningOptions { BaseUrl = "http://localhost:8000" };

builder.Services.AddApplication();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICorrelationIdAccessor, HttpCorrelationIdAccessor>();
builder.Services.AddInfrastructure(connectionString, jwtOptions, mlOptions);

// Trazas distribuidas opcionales (Docker Compose): se activan cuando se
// configura el endpoint OTLP (p. ej. Aspire Dashboard). Sin endpoint, el
// tracing queda deshabilitado y el API se comporta igual que antes.
var otlpEndpoint = builder.Configuration["OpenTelemetry:OtlpEndpoint"];
if (!string.IsNullOrWhiteSpace(otlpEndpoint))
{
    builder.Services.AddOpenTelemetry()
        .ConfigureResource(resource => resource.AddService(serviceName: "smart-bakery-api"))
        .WithTracing(tracing => tracing
            .AddAspNetCoreInstrumentation()
            .AddHttpClientInstrumentation(options => options.RecordException = true)
            .AddEntityFrameworkCoreInstrumentation()
            .AddOtlpExporter(options =>
            {
                options.Endpoint = new Uri(otlpEndpoint.TrimEnd('/'));
                options.Protocol = OpenTelemetry.Exporter.OtlpExportProtocol.HttpProtobuf;
            }));
}

const string FrontendCorsPolicy = "Frontend";

builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi();

// Health check real: además de que la app responde, verifica conectividad con PostgreSQL.
builder.Services.AddHealthChecks()
    .AddNpgSql(connectionString);

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        // Sin esto, el validador renombra "sub" → ClaimTypes.NameIdentifier
        // y el claim llega con otro nombre a los controllers.
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidAudience = jwtOptions.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.Secret)),
            // Los claims del token usan nombres cortos ("sub", "role").
            NameClaimType = "sub",
            RoleClaimType = "role",
            ClockSkew = TimeSpan.FromMinutes(1)
        };
    });

builder.Services.AddAuthorization();

// Protección anti fuerza bruta en el login: 5 intentos/minuto por IP (configurable).
var loginPermitLimit = builder.Configuration.GetValue<int?>("RateLimiting:LoginPermitLimit") ?? 5;
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("login", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = loginPermitLimit,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
    options.OnRejected = async (context, token) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        await context.HttpContext.Response.WriteAsJsonAsync(
            new { status = 429, message = "Too many login attempts. Please try again later.", errors = new { } },
            token);
    };
});

builder.Services.AddCors(options =>
{
    options.AddPolicy(FrontendCorsPolicy, policy =>
    {
        var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod();
    });
});

var app = builder.Build();

// Primero el middleware de correlación y excepciones.
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "Smart Bakery API v1"));
}

app.UseHttpsRedirection();
app.UseCors(FrontendCorsPolicy);

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

// Opcional (Docker Compose): aplica migraciones pendientes al arrancar con
// reintentos por si PostgreSQL acaba de inicializarse. Desactivado por defecto.
if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    for (var attempt = 1; ; attempt++)
    {
        try
        {
            await db.Database.MigrateAsync();
            break;
        }
        catch when (attempt < 10)
        {
            await Task.Delay(TimeSpan.FromSeconds(3));
        }
    }
}

app.MapHealthChecks("/health");
app.MapControllers();

app.Run();

public partial class Program;
