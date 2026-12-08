using FluentValidation;
using MediatR;
using SmartBakery.Application.Common.Exceptions;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Domain.Entities;

namespace SmartBakery.Application.Auth.Commands;

public sealed record LoginCommand(string Email, string Password) : IRequest<AuthResponseDto>;

public sealed class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    public LoginCommandValidator()
    {
        RuleFor(c => c.Email).NotEmpty().EmailAddress();
        RuleFor(c => c.Password).NotEmpty();
    }
}

public sealed class LoginCommandHandler(
    IRepository<User> userRepository,
    IPasswordHasher passwordHasher,
    ITokenService tokenService)
    : IRequestHandler<LoginCommand, AuthResponseDto>
{
    public async Task<AuthResponseDto> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();

        var user = (await userRepository.ListAsync(u => u.Email == normalizedEmail, cancellationToken, u => u.Role!))
            .FirstOrDefault();

        // Mismo mensaje para "no existe" y "contraseña incorrecta": no se
        // revela si un email está registrado (user enumeration).
        if (user is null || !passwordHasher.Verify(user.PasswordHash, request.Password))
            throw new UnauthorizedException("Invalid email or password.");

        if (!user.IsActive)
            throw new UnauthorizedException("This account is deactivated.");

        var token = tokenService.GenerateToken(user, user.Role.Name);

        return new AuthResponseDto(token.AccessToken, token.ExpiresAt, UserDto.FromEntity(user, user.Role.Name));
    }
}
