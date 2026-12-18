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
    IRepository<RefreshToken> refreshTokenRepository,
    IPasswordHasher passwordHasher,
    ITokenService tokenService)
    : IRequestHandler<LoginCommand, AuthResponseDto>
{
    public async Task<AuthResponseDto> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();

        var user = (await userRepository.ListAsync(u => u.Email == normalizedEmail, cancellationToken, u => u.Role!))
            .FirstOrDefault();

        var now = DateTime.UtcNow;

        // Mismo mensaje para "no existe" y "contraseña incorrecta": no se
        // revela si un email está registrado (user enumeration).
        if (user is null || !passwordHasher.Verify(user.PasswordHash, request.Password))
        {
            if (user is not null)
            {
                user.RegisterFailedLogin(now);
                userRepository.Update(user);
                await userRepository.SaveChangesAsync(cancellationToken);
            }
            throw new UnauthorizedException("Invalid email or password.");
        }

        if (user.IsLockedAt(now))
            throw new UnauthorizedException("Account is temporarily locked due to failed login attempts. Try again later.");

        if (!user.IsActive)
            throw new UnauthorizedException("This account is deactivated.");

        user.RegisterSuccessfulLogin();
        userRepository.Update(user);

        var accessToken = tokenService.GenerateToken(user, user.Role.Name);
        var refreshTokenValue = tokenService.GenerateRefreshToken();
        var refreshExpiresAt = now.AddDays(7);

        refreshTokenRepository.Add(RefreshToken.Create(
            user.Id, tokenService.HashRefreshToken(refreshTokenValue), refreshExpiresAt));

        await userRepository.SaveChangesAsync(cancellationToken);

        return new AuthResponseDto(
            accessToken.AccessToken,
            accessToken.ExpiresAt,
            UserDto.FromEntity(user, user.Role.Name),
            refreshTokenValue,
            refreshExpiresAt);
    }
}
