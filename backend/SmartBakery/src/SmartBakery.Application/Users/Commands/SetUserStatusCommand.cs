using FluentValidation;
using MediatR;
using SmartBakery.Application.Common.Exceptions;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Domain.Common;
using SmartBakery.Domain.Entities;

namespace SmartBakery.Application.Users.Commands;

public sealed record SetUserStatusCommand(Guid Id, Guid ActorUserId, bool IsActive)
    : IRequest<UserManagementDto>;

public sealed class SetUserStatusCommandValidator : AbstractValidator<SetUserStatusCommand>
{
    public SetUserStatusCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();
        RuleFor(c => c.ActorUserId).NotEmpty();
    }
}

public sealed class SetUserStatusCommandHandler(IRepository<User> userRepository)
    : IRequestHandler<SetUserStatusCommand, UserManagementDto>
{
    public async Task<UserManagementDto> Handle(SetUserStatusCommand request, CancellationToken cancellationToken)
    {
        var user = await userRepository.FindAsync(request.Id, cancellationToken, u => u.Role!)
            ?? throw new NotFoundException(nameof(User), request.Id);

        if (request.Id == request.ActorUserId && !request.IsActive)
            throw new DomainException("You cannot deactivate your own account.");

        if (request.IsActive) user.Activate();
        else user.Deactivate();

        userRepository.Update(user);
        await userRepository.SaveChangesAsync(cancellationToken);

        return UserManagementDto.FromEntity(user, user.Role!.Name);
    }
}
