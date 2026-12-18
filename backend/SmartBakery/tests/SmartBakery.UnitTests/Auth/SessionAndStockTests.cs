using NSubstitute;
using SmartBakery.Application.Auth.Commands;
using SmartBakery.Application.Common.Exceptions;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Application.Predictions.Queries;
using SmartBakery.Domain.Common;
using SmartBakery.Domain.Entities;

namespace SmartBakery.UnitTests.Auth;

public class SessionAndStockTests
{
    private static readonly DateTime Now = DateTime.UtcNow;

    [Fact]
    public void User_FiveFailedAttempts_LocksFor15Minutes()
    {
        var user = User.Create("ana", "ana@smartbakery.local", "hash", Guid.NewGuid());
        for (var i = 0; i < 5; i++)
            user.RegisterFailedLogin(Now);

        Assert.True(user.IsLockedAt(Now.AddMinutes(5)));
        Assert.False(user.IsLockedAt(Now.AddMinutes(16)));

        user.RegisterSuccessfulLogin();
        Assert.False(user.IsLockedAt(Now));
    }

    [Fact]
    public async Task RefreshSession_RotatesToken_AndRejectsReusedToken()
    {
        var role = Role.Create(Role.Employee);
        var user = User.Create("ana", "ana@smartbakery.local", "hash", role.Id);
        typeof(User).GetProperty(nameof(User.Role))!.SetValue(user, role);

        var oldToken = RefreshToken.Create(user.Id, "old-hash", Now.AddDays(7));
        typeof(RefreshToken).GetProperty(nameof(RefreshToken.User))!.SetValue(oldToken, user);
        var repo = Substitute.For<IRepository<RefreshToken>>();
        repo.ListAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<RefreshToken, bool>>>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<System.Linq.Expressions.Expression<Func<RefreshToken, object?>>[]>())
            .Returns(call =>
            {
                var pred = call.ArgAt<System.Linq.Expressions.Expression<Func<RefreshToken, bool>>>(0).Compile();
                return (IReadOnlyList<RefreshToken>)new[] { oldToken }.Where(pred).ToList();
            });

        var tokens = Substitute.For<ITokenService>();
        tokens.HashRefreshToken("old-value").Returns("old-hash");
        tokens.GenerateRefreshToken().Returns("new-value");
        tokens.HashRefreshToken("new-value").Returns("new-hash");
        tokens.GenerateToken(Arg.Any<User>(), Arg.Any<string>()).Returns(new TokenResult("jwt", Now.AddHours(1)));

        var result = await new RefreshSessionCommandHandler(repo, tokens)
            .Handle(new RefreshSessionCommand("old-value"), TestContext.Current.CancellationToken);

        Assert.NotNull(oldToken.RevokedAt);
        Assert.Equal("new-hash", oldToken.ReplacedByTokenHash);
        Assert.Equal("new-value", result.RefreshToken);
        repo.Received(1).Add(Arg.Any<RefreshToken>());

        // Reusar el token ya revocado lanza 401
        await Assert.ThrowsAsync<UnauthorizedException>(() => new RefreshSessionCommandHandler(repo, tokens)
            .Handle(new RefreshSessionCommand("old-value"), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ChangePassword_RevokesAllActiveSessions()
    {
        var role = Role.Create(Role.Employee);
        var user = User.Create("ana", "ana@smartbakery.local", "old-hash", role.Id);
        var active = RefreshToken.Create(user.Id, "hash1", Now.AddDays(7));
        var userRepo = Substitute.For<IRepository<User>>();
        var tokenRepo = Substitute.For<IRepository<RefreshToken>>();
        var hasher = Substitute.For<IPasswordHasher>();
        userRepo.FindAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        hasher.Verify("old-hash", "old-pass").Returns(true);
        hasher.Hash("NewPass123!").Returns("new-hash");
        tokenRepo.ListAsync(Arg.Any<System.Linq.Expressions.Expression<Func<RefreshToken, bool>>>(), Arg.Any<CancellationToken>())
            .Returns([active]);

        await new ChangePasswordCommandHandler(userRepo, tokenRepo, hasher)
            .Handle(new ChangePasswordCommand(user.Id, "old-pass", "NewPass123!"), TestContext.Current.CancellationToken);

        Assert.NotNull(active.RevokedAt);
        Assert.Equal("new-hash", user.PasswordHash);
    }

    [Fact]
    public async Task ProductionPlan_ComparesForecastAgainstStock()
    {
        var product = Product.Create(Guid.NewGuid(), "Pastel de Chocolate", null, 350m);
        product.ReceiveStock(10);
        product.AdjustStock(-2); // 8 en stock

        var ml = Substitute.For<IMachineLearningClient>();
        var products = Substitute.For<IRepository<Product>>();
        products.ListAsync(Arg.Any<System.Linq.Expressions.Expression<Func<Product, bool>>>(), Arg.Any<CancellationToken>())
            .Returns([product]);
        ml.ForecastAsync(7, null, Arg.Any<CancellationToken>())
            .Returns(new DemandForecastResult(
                DateOnly.FromDateTime(Now), 7, "random_forest", "v1",
                [new ProductDemandForecast(product.Id, product.Name, 20.4m, 16m, 25m, [])]));

        var result = await new GetProductionPlanQueryHandler(ml, products)
            .Handle(new GetProductionPlanQuery(7), TestContext.Current.CancellationToken);

        Assert.Equal(8, result.Items[0].Stock);
        Assert.Equal(13m, result.Items[0].RequiredProduction); // ceil(20.4 - 8)
    }
}
