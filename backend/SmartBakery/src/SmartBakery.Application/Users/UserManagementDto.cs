using SmartBakery.Domain.Entities;

namespace SmartBakery.Application.Users;

public sealed record UserManagementDto(
    Guid Id,
    string Username,
    string Email,
    string Role,
    bool IsActive,
    DateTime CreatedAt)
{
    public static UserManagementDto FromEntity(User user, string roleName) =>
        new(user.Id, user.Username, user.Email, roleName, user.IsActive, user.CreatedAt);
}
