using NSubstitute;
using SmartBakery.Application.Common.Exceptions;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Application.Users.Commands;
using SmartBakery.Domain.Common;
using SmartBakery.Domain.Entities;

namespace SmartBakery.UnitTests.Users;

public class UserManagementTests
{
    private readonly IRepository<User> _userRepository = Substitute.For<IRepository<User>>();
    private readonly IRepository<Role> _roleRepository = Substitute.For<IRepository<Role>>();

    private static User UserWithRole(Role role)
    {
        var user = User.Create("ana", "ana@smartbakery.local", "hash", role.Id);
        typeof(User).GetProperty(nameof(User.Role))!.SetValue(user, role);
        return user;
    }

    [Fact]
    public async Task ChangeRole_AdminChangingOtherUser_Succeeds()
    {
        var employee = Role.Create(Role.Employee);
        var adminRole = Role.Create(Role.Admin);
        var target = UserWithRole(employee);
        var actorId = Guid.NewGuid();

        _userRepository.FindAsync(
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<System.Linq.Expressions.Expression<Func<User, object?>>[]>())
            .Returns(target);
        _roleRepository.ListAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<Role, bool>>>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<System.Linq.Expressions.Expression<Func<Role, object?>>[]>())
            .Returns([adminRole]);

        var result = await new ChangeUserRoleCommandHandler(_userRepository, _roleRepository)
            .Handle(new ChangeUserRoleCommand(target.Id, actorId, Role.Admin), TestContext.Current.CancellationToken);

        Assert.Equal(Role.Admin, result.Role);
        Assert.Equal(adminRole.Id, target.RoleId);
    }

    [Fact]
    public async Task ChangeRole_OnSelf_IsForbidden()
    {
        var role = Role.Create(Role.Admin);
        var self = UserWithRole(role);
        _userRepository.FindAsync(
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<System.Linq.Expressions.Expression<Func<User, object?>>[]>())
            .Returns(self);

        await Assert.ThrowsAsync<DomainException>(() => new ChangeUserRoleCommandHandler(_userRepository, _roleRepository)
            .Handle(new ChangeUserRoleCommand(self.Id, self.Id, Role.Employee), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task SetStatus_DeactivatingSelf_IsForbidden_ButCanDeactivateOthers()
    {
        var role = Role.Create(Role.Employee);
        var self = UserWithRole(role);
        var other = UserWithRole(role);
        _userRepository.FindAsync(
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<System.Linq.Expressions.Expression<Func<User, object?>>[]>())
            .Returns(call => call.ArgAt<Guid>(0) == self.Id ? self : other);

        await Assert.ThrowsAsync<DomainException>(() => new SetUserStatusCommandHandler(_userRepository)
            .Handle(new SetUserStatusCommand(self.Id, self.Id, false), TestContext.Current.CancellationToken));

        var result = await new SetUserStatusCommandHandler(_userRepository)
            .Handle(new SetUserStatusCommand(other.Id, self.Id, false), TestContext.Current.CancellationToken);
        Assert.False(result.IsActive);
    }

    [Fact]
    public async Task ChangeRole_InvalidRoleName_FailsValidation()
    {
        var result = await new ChangeUserRoleCommandValidator().ValidateAsync(
            new ChangeUserRoleCommand(Guid.NewGuid(), Guid.NewGuid(), "SuperAdmin"),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsValid);
    }
}
