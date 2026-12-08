using MediatR;
using SmartBakery.Application.Common.Exceptions;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Domain.Entities;

namespace SmartBakery.Application.Auth.Queries;

/// <summary>Devuelve el usuario autenticado (GET /api/v1/auth/me).</summary>
public sealed record GetCurrentUserQuery(Guid UserId) : IRequest<UserDto>;

public sealed class GetCurrentUserQueryHandler(IRepository<User> userRepository)
    : IRequestHandler<GetCurrentUserQuery, UserDto>
{
    public async Task<UserDto> Handle(GetCurrentUserQuery request, CancellationToken cancellationToken)
    {
        var user = await userRepository.FindAsync(request.UserId, cancellationToken, u => u.Role!)
            ?? throw new NotFoundException(nameof(User), request.UserId);

        return UserDto.FromEntity(user, user.Role.Name);
    }
}
