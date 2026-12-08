using Microsoft.AspNetCore.Identity;
using SmartBakery.Application.Common.Interfaces;

namespace SmartBakery.Infrastructure.Authentication;

/// <summary>
/// Hash de contraseñas con PBKDF2 (el PasswordHasher de ASP.NET Core Identity,
/// usado aquí como librería aislada, sin el resto de Identity). El formato del
/// hash incluye sal y número de iteraciones, y es verificable de forma segura.
/// </summary>
public sealed class PasswordHasherService : IPasswordHasher
{
    private readonly PasswordHasher<object> _hasher = new();

    public string Hash(string password) => _hasher.HashPassword(this, password);

    public bool Verify(string passwordHash, string password) =>
        _hasher.VerifyHashedPassword(this, passwordHash, password) != PasswordVerificationResult.Failed;
}
