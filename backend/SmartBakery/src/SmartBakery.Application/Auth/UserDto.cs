using SmartBakery.Domain.Entities;

namespace SmartBakery.Application.Auth;

/// <summary>Vista pública de un usuario: nunca incluye el hash de la contraseña.</summary>
public sealed record UserDto(Guid Id, string Username, string Email, string Role)
{
    public static UserDto FromEntity(User user, string roleName) =>
        new(user.Id, user.Username, user.Email, roleName);
}

public sealed record AuthResponseDto(
    string AccessToken,
    DateTime ExpiresAt,
    UserDto User,
    string RefreshToken,
    DateTime RefreshTokenExpiresAt);
