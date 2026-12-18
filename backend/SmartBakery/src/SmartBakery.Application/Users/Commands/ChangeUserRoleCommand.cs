using FluentValidation;
using MediatR;
using SmartBakery.Application.Common.Exceptions;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Domain.Common;
using SmartBakery.Domain.Entities;

namespace SmartBakery.Application.Users.Commands;

public sealed record ChangeUserRoleCommand(Guid Id, Guid ActorUserId, string Role)
    : IRequest<UserManagementDto>;

public sealed class ChangeUserRoleCommandValidator : AbstractValidator<ChangeUserRoleCommand>
{
    public ChangeUserRoleCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();
        RuleFor(c => c.ActorUserId).NotEmpty();
        RuleFor(c => c.Role).Must(r => r is Role.Admin or Role.Employee)
            .WithMessage($"Role must be '{Role.Admin}' or '{Role.Employee}'.");
    }
}

public sealed class ChangeUserRoleCommandHandler(
    IRepository<User> userRepository,
    IRepository<Role> roleRepository)
    : IRequestHandler<ChangeUserRoleCommand, UserManagementDto>
{
    public async Task<UserManagementDto> Handle(ChangeUserRoleCommand request, CancellationToken cancellationToken)
    {
        var user = await userRepository.FindAsync(request.Id, cancellationToken, u => u.Role!)
            ?? throw new NotFoundException(nameof(User), request.Id);

        // Un admin no puede quitarse el rol a sí mismo y dejar la app sin administradores.
        if (request.Id == request.ActorUserId)
            throw new DomainException("You cannot change your own role.");

        var targetRole = (await roleRepository.ListAsync(r => r.Name == request.Role, cancellationToken))
            .FirstOrDefault()
            ?? throw new InvalidOperationException($"Role '{request.Role}' is not seeded.");

        user.ChangeRole(targetRole.Id);
        userRepository.Update(user);
        await userRepository.SaveChangesAsync(cancellationToken);

        return UserManagementDto.FromEntity(user, targetRole.Name);
    }
}
