using FluentValidation;
using MediatR;
using SmartBakery.Application.Common.Exceptions;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Domain.Entities;

namespace SmartBakery.Application.Auth.Commands;

/// <summary>
/// Registra un usuario nuevo. El rol inicial es siempre Employee; la
/// promoción a Admin la hará un Admin desde la gestión de usuarios (fase posterior).
/// </summary>
public sealed record RegisterUserCommand(string Username, string Email, string Password)
    : IRequest<UserDto>;

public sealed class RegisterUserCommandValidator : AbstractValidator<RegisterUserCommand>
{
    public RegisterUserCommandValidator()
    {
        RuleFor(c => c.Username).NotEmpty().MaximumLength(User.UsernameMaxLength);
        RuleFor(c => c.Email).NotEmpty().EmailAddress().MaximumLength(User.EmailMaxLength);
        RuleFor(c => c.Password).NotEmpty().MinimumLength(8).MaximumLength(100);
    }
}

public sealed class RegisterUserCommandHandler(
    IRepository<User> userRepository,
    IRepository<Role> roleRepository,
    IPasswordHasher passwordHasher)
    : IRequestHandler<RegisterUserCommand, UserDto>
{
    public async Task<UserDto> Handle(RegisterUserCommand request, CancellationToken cancellationToken)
    {
        // User.Create normaliza el email a minúsculas; la comparación usa
        // la misma normalización para detectar duplicados.
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();

        if (await userRepository.AnyAsync(u => u.Email == normalizedEmail, cancellationToken))
            throw new ConflictException($"Email '{normalizedEmail}' is already registered.");

        if (await userRepository.AnyAsync(u => u.Username == request.Username, cancellationToken))
            throw new ConflictException($"Username '{request.Username}' is already taken.");

        var employeeRole = (await roleRepository.ListAsync(r => r.Name == Role.Employee, cancellationToken))
            .FirstOrDefault()
            // Si falta el seed de roles es un error del sistema, no del cliente.
            ?? throw new InvalidOperationException($"Role '{Role.Employee}' is not seeded in the database.");

        var user = User.Create(
            request.Username,
            normalizedEmail,
            passwordHasher.Hash(request.Password),
            employeeRole.Id);

        userRepository.Add(user);
        await userRepository.SaveChangesAsync(cancellationToken);

        return UserDto.FromEntity(user, employeeRole.Name);
    }
}
