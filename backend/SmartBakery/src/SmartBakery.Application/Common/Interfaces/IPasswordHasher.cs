namespace SmartBakery.Application.Common.Interfaces;

/// <summary>
/// Hash y verificación de contraseñas. La implementación (PBKDF2, BCrypt...)
/// es un detalle técnico que vive en Infrastructure; el dominio y los casos
/// de uso solo conocen esta abstracción.
/// </summary>
public interface IPasswordHasher
{
    string Hash(string password);

    bool Verify(string passwordHash, string password);
}
