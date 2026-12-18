using NSubstitute;
using SmartBakery.Application.Auth.Commands;
using SmartBakery.Application.Common.Exceptions;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Domain.Entities;

namespace SmartBakery.UnitTests.Auth;

public class RegisterUserCommandValidatorTests
{
    private readonly RegisterUserCommandValidator _validator = new();

    [Fact]
    public void ValidCommand_HasNoErrors()
    {
        var result = _validator.Validate(new RegisterUserCommand("ana", "ana@smartbakery.local", "Password123!"));

        Assert.Empty(result.Errors);
    }

    [Theory]
    [InlineData("")]
    [InlineData("no-es-un-email")]
    public void InvalidEmail_HasError(string email)
    {
        var result = _validator.Validate(new RegisterUserCommand("ana", email, "Password123!"));

        Assert.Contains(result.Errors, e => e.PropertyName == nameof(RegisterUserCommand.Email));
    }

    [Theory]
    [InlineData("")]
    [InlineData("corta12")]
    public void ShortPassword_HasError(string password)
    {
        var result = _validator.Validate(new RegisterUserCommand("ana", "ana@smartbakery.local", password));

        Assert.Contains(result.Errors, e => e.PropertyName == nameof(RegisterUserCommand.Password));
    }
}

public class RegisterUserCommandHandlerTests
{
    private readonly IRepository<User> _userRepository = Substitute.For<IRepository<User>>();
    private readonly IRepository<Role> _roleRepository = Substitute.For<IRepository<Role>>();
    private readonly IPasswordHasher _passwordHasher = Substitute.For<IPasswordHasher>();

    private static readonly Role EmployeeRole = Role.Create(Role.Employee);

    private RegisterUserCommandHandler CreateHandler() =>
        new(_userRepository, _roleRepository, _passwordHasher);

    private void SetupEmployeeRole() =>
        _roleRepository.ListAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<Role, bool>>>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<System.Linq.Expressions.Expression<Func<Role, object?>>[]>())
            .Returns([EmployeeRole]);

    [Fact]
    public async Task Handle_DuplicateEmail_ThrowsConflictException()
    {
        _userRepository.AnyAsync(Arg.Any<System.Linq.Expressions.Expression<Func<User, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(true);

        await Assert.ThrowsAsync<ConflictException>(() => CreateHandler().Handle(
            new RegisterUserCommand("ana", "ana@smartbakery.local", "Password123!"),
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Handle_EmployeeRoleNotSeeded_ThrowsInvalidOperationException()
    {
        _roleRepository.ListAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<Role, bool>>>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<System.Linq.Expressions.Expression<Func<Role, object?>>[]>())
            .Returns([]);

        await Assert.ThrowsAsync<InvalidOperationException>(() => CreateHandler().Handle(
            new RegisterUserCommand("ana", "ana@smartbakery.local", "Password123!"),
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Handle_ValidCommand_CreatesUserWithEmployeeRoleAndHashedPassword()
    {
        SetupEmployeeRole();
        _passwordHasher.Hash("Password123!").Returns("hashed-password");

        var result = await CreateHandler().Handle(
            new RegisterUserCommand("ana", "Ana@SmartBakery.Local", "Password123!"),
            TestContext.Current.CancellationToken);

        Assert.Equal("ana", result.Username);
        // El email se normaliza a minúsculas.
        Assert.Equal("ana@smartbakery.local", result.Email);
        Assert.Equal(Role.Employee, result.Role);

        _userRepository.Received(1).Add(Arg.Is<User>(u => u.PasswordHash == "hashed-password"));
        await _userRepository.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}

public class LoginCommandHandlerTests
{
    private readonly IRepository<User> _userRepository = Substitute.For<IRepository<User>>();
    private readonly IRepository<SmartBakery.Domain.Entities.RefreshToken> _refreshTokenRepository = Substitute.For<IRepository<SmartBakery.Domain.Entities.RefreshToken>>();
    private readonly IPasswordHasher _passwordHasher = Substitute.For<IPasswordHasher>();
    private readonly ITokenService _tokenService = Substitute.For<ITokenService>();

    private LoginCommandHandler CreateHandler() =>
        new(_userRepository, _refreshTokenRepository, _passwordHasher, _tokenService);

    // NOTA: el tercer argumento (params includes) debe matchearse explícitamente;
    // si se omite, NSubstitute solo matchea llamadas con el array vacío.
    private void SetupUserList(IReadOnlyList<User> users) =>
        _userRepository.ListAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<User, bool>>>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<System.Linq.Expressions.Expression<Func<User, object?>>[]>())
            .Returns(users);

    private User SetupUser(bool isActive = true)
    {
        var user = User.Create("ana", "ana@smartbakery.local", "hashed-password", Guid.NewGuid());
        if (!isActive)
            user.Deactivate();

        // La navegación Role tiene setter privado (lo usa EF Core); en el test
        // se asigna por reflexión porque el handler la necesita para el DTO.
        SetPrivateProperty(user, nameof(User.Role), Role.Create(Role.Employee));

        SetupUserList([user]);

        return user;
    }

    private static void SetPrivateProperty(object target, string propertyName, object value) =>
        typeof(User).GetProperty(propertyName)!.SetValue(target, value);

    [Fact]
    public async Task Handle_UserNotFound_ThrowsUnauthorizedException()
    {
        SetupUserList([]);

        await Assert.ThrowsAsync<UnauthorizedException>(() => CreateHandler().Handle(
            new LoginCommand("nadie@smartbakery.local", "Password123!"),
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Handle_WrongPassword_ThrowsUnauthorizedException()
    {
        SetupUser();
        _passwordHasher.Verify(Arg.Any<string>(), Arg.Any<string>()).Returns(false);

        await Assert.ThrowsAsync<UnauthorizedException>(() => CreateHandler().Handle(
            new LoginCommand("ana@smartbakery.local", "WrongPassword1"),
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Handle_InactiveUser_ThrowsUnauthorizedException()
    {
        SetupUser(isActive: false);
        _passwordHasher.Verify(Arg.Any<string>(), Arg.Any<string>()).Returns(true);

        await Assert.ThrowsAsync<UnauthorizedException>(() => CreateHandler().Handle(
            new LoginCommand("ana@smartbakery.local", "Password123!"),
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Handle_ValidCredentials_ReturnsTokenAndUser()
    {
        SetupUser();
        _passwordHasher.Verify(Arg.Any<string>(), Arg.Any<string>()).Returns(true);
        var expiresAt = DateTime.UtcNow.AddHours(1);
        _tokenService.GenerateToken(Arg.Any<User>(), Arg.Any<string>())
            .Returns(new TokenResult("jwt-token", expiresAt));
        _tokenService.GenerateRefreshToken().Returns("refresh-value");
        _tokenService.HashRefreshToken("refresh-value").Returns(new string('a', 64));

        var result = await CreateHandler().Handle(
            new LoginCommand("ana@smartbakery.local", "Password123!"),
            TestContext.Current.CancellationToken);

        Assert.Equal("jwt-token", result.AccessToken);
        Assert.Equal(expiresAt, result.ExpiresAt);
        Assert.Equal("refresh-value", result.RefreshToken);
        Assert.Equal("ana", result.User.Username);
        Assert.Equal(Role.Employee, result.User.Role);
    }
}
