using MediatR;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Domain.Entities;

namespace SmartBakery.Application.Users.Queries;

public sealed record GetUsersQuery : IRequest<IReadOnlyList<UserManagementDto>>;

public sealed class GetUsersQueryHandler(IRepository<User> userRepository)
    : IRequestHandler<GetUsersQuery, IReadOnlyList<UserManagementDto>>
{
    public async Task<IReadOnlyList<UserManagementDto>> Handle(GetUsersQuery request, CancellationToken cancellationToken)
    {
        var users = await userRepository.ListAsync(predicate: null, cancellationToken, u => u.Role!);
        return [.. users.OrderBy(u => u.Username).Select(u => UserManagementDto.FromEntity(u, u.Role!.Name))];
    }
}
