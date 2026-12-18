using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartBakery.Application.Users;
using SmartBakery.Application.Users.Commands;
using SmartBakery.Application.Users.Queries;

namespace SmartBakery.API.Controllers;

/// <summary>Gestión de usuarios (solo Admin).</summary>
[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/v1/[controller]")]
public sealed class UsersController(ISender sender) : ControllerBase
{
    public sealed record ChangeRoleRequest(string Role);
    public sealed record SetStatusRequest(bool IsActive);

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<UserManagementDto>>> GetUsers(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetUsersQuery(), cancellationToken);
        return Ok(result);
    }

    [HttpPatch("{id:guid}/role")]
    public async Task<ActionResult<UserManagementDto>> ChangeRole(Guid id, ChangeRoleRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ChangeUserRoleCommand(id, User.GetUserId(), request.Role), cancellationToken);
        return Ok(result);
    }

    [HttpPatch("{id:guid}/status")]
    public async Task<ActionResult<UserManagementDto>> SetStatus(Guid id, SetStatusRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetUserStatusCommand(id, User.GetUserId(), request.IsActive), cancellationToken);
        return Ok(result);
    }
}
