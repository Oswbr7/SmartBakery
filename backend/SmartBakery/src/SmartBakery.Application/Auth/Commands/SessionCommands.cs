using FluentValidation;
using MediatR;
using SmartBakery.Application.Common.Exceptions;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Domain.Common;
using SmartBakery.Domain.Entities;

namespace SmartBakery.Application.Auth.Commands;

public sealed record RefreshSessionCommand(string RefreshToken) : IRequest<AuthResponseDto>;

public sealed class RefreshSessionCommandValidator : AbstractValidator<RefreshSessionCommand>
{
    public RefreshSessionCommandValidator() => RuleFor(c => c.RefreshToken).NotEmpty();
}

/// <summary>
/// Rota el refresh token: revoca el actual, emite uno nuevo y devuelve un
/// nuevo access token. Un token revocado o expirado devuelve 401.
/// </summary>
public sealed class RefreshSessionCommandHandler(
    IRepository<RefreshToken> refreshTokenRepository,
    ITokenService tokenService)
    : IRequestHandler<RefreshSessionCommand, AuthResponseDto>
{
    public async Task<AuthResponseDto> Handle(RefreshSessionCommand request, CancellationToken cancellationToken)
    {
        var hash = tokenService.HashRefreshToken(request.RefreshToken);
        var existing = (await refreshTokenRepository.ListAsync(
            t => t.TokenHash == hash, cancellationToken, t => t.User!.Role!)).FirstOrDefault();

        var now = DateTime.UtcNow;
        if (existing is null || !existing.IsActiveAt(now) || !existing.User.IsActive)
            throw new UnauthorizedException("Refresh token is invalid or expired.");

        var newValue = tokenService.GenerateRefreshToken();
        var newHash = tokenService.HashRefreshToken(newValue);
        var newExpiresAt = now.AddDays(7);

        existing.Revoke(now, newHash);
        refreshTokenRepository.Update(existing);
        refreshTokenRepository.Add(RefreshToken.Create(existing.UserId, newHash, newExpiresAt));
        await refreshTokenRepository.SaveChangesAsync(cancellationToken);

        var access = tokenService.GenerateToken(existing.User, existing.User.Role!.Name);
        return new AuthResponseDto(
            access.AccessToken,
            access.ExpiresAt,
            UserDto.FromEntity(existing.User, existing.User.Role.Name),
            newValue,
            newExpiresAt);
    }
}

public sealed record LogoutCommand(string? RefreshToken) : IRequest<Unit>;

public sealed class LogoutCommandHandler(
    IRepository<RefreshToken> refreshTokenRepository,
    ITokenService tokenService)
    : IRequestHandler<LogoutCommand, Unit>
{
    public async Task<Unit> Handle(LogoutCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
            return Unit.Value;

        var hash = tokenService.HashRefreshToken(request.RefreshToken);
        var existing = (await refreshTokenRepository.ListAsync(
            t => t.TokenHash == hash, cancellationToken)).FirstOrDefault();

        if (existing is not null && existing.RevokedAt is null)
        {
            existing.Revoke(DateTime.UtcNow);
            refreshTokenRepository.Update(existing);
            await refreshTokenRepository.SaveChangesAsync(cancellationToken);
        }

        return Unit.Value;
    }
}

public sealed record ChangePasswordCommand(Guid UserId, string CurrentPassword, string NewPassword)
    : IRequest<Unit>;

public sealed class ChangePasswordCommandValidator : AbstractValidator<ChangePasswordCommand>
{
    public ChangePasswordCommandValidator()
    {
        RuleFor(c => c.UserId).NotEmpty();
        RuleFor(c => c.CurrentPassword).NotEmpty();
        RuleFor(c => c.NewPassword).NotEmpty().MinimumLength(8).MaximumLength(100);
    }
}

public sealed class ChangePasswordCommandHandler(
    IRepository<User> userRepository,
    IRepository<RefreshToken> refreshTokenRepository,
    IPasswordHasher passwordHasher)
    : IRequestHandler<ChangePasswordCommand, Unit>
{
    public async Task<Unit> Handle(ChangePasswordCommand request, CancellationToken cancellationToken)
    {
        var user = await userRepository.FindAsync(request.UserId, cancellationToken)
            ?? throw new NotFoundException(nameof(User), request.UserId);

        if (!passwordHasher.Verify(user.PasswordHash, request.CurrentPassword))
            throw new DomainException("Current password is incorrect.");

        user.ChangePasswordHash(passwordHasher.Hash(request.NewPassword));
        userRepository.Update(user);

        // Cambiar la contraseña cierra todas las sesiones activas.
        var now = DateTime.UtcNow;
        var activeTokens = await refreshTokenRepository.ListAsync(
            t => t.UserId == user.Id && t.RevokedAt == null && t.ExpiresAt > now, cancellationToken);
        foreach (var token in activeTokens)
        {
            token.Revoke(now);
            refreshTokenRepository.Update(token);
        }

        await userRepository.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}
