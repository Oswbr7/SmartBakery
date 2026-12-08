using NSubstitute;
using SmartBakery.Application.Categories.Commands;
using SmartBakery.Application.Common.Exceptions;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Domain.Entities;

namespace SmartBakery.UnitTests.Categories;

public class CreateCategoryCommandTests
{
    private readonly IRepository<Category> _categoryRepository = Substitute.For<IRepository<Category>>();

    private CreateCategoryCommandHandler CreateHandler() => new(_categoryRepository);

    [Fact]
    public async Task Handle_DuplicateName_ThrowsConflictException()
    {
        _categoryRepository.AnyAsync(Arg.Any<System.Linq.Expressions.Expression<Func<Category, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(true);

        await Assert.ThrowsAsync<ConflictException>(() => CreateHandler().Handle(
            new CreateCategoryCommand("Pasteles", null),
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Handle_ValidCommand_CreatesActiveCategory()
    {
        _categoryRepository.AnyAsync(Arg.Any<System.Linq.Expressions.Expression<Func<Category, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(false);

        var result = await CreateHandler().Handle(
            new CreateCategoryCommand("Pasteles", "Pasteles completos"),
            TestContext.Current.CancellationToken);

        Assert.Equal("Pasteles", result.Name);
        Assert.True(result.IsActive);

        _categoryRepository.Received(1).Add(Arg.Any<Category>());
        await _categoryRepository.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public void Validator_EmptyName_HasError()
    {
        var result = new CreateCategoryCommandValidator().Validate(new CreateCategoryCommand("", null));

        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateCategoryCommand.Name));
    }
}

public class UpdateCategoryCommandTests
{
    private readonly IRepository<Category> _categoryRepository = Substitute.For<IRepository<Category>>();

    [Fact]
    public async Task Handle_CategoryNotFound_ThrowsNotFoundException()
    {
        var id = Guid.NewGuid();
        _categoryRepository.FindAsync(id, Arg.Any<CancellationToken>())
            .Returns((Category?)null);

        await Assert.ThrowsAsync<NotFoundException>(() => new UpdateCategoryCommandHandler(_categoryRepository)
            .Handle(new UpdateCategoryCommand(id, "Nuevo nombre", null), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Handle_NameTakenByAnotherCategory_ThrowsConflictException()
    {
        var category = Category.Create("Pasteles");
        _categoryRepository.FindAsync(category.Id, Arg.Any<CancellationToken>())
            .Returns(category);
        _categoryRepository.AnyAsync(Arg.Any<System.Linq.Expressions.Expression<Func<Category, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(true);

        await Assert.ThrowsAsync<ConflictException>(() => new UpdateCategoryCommandHandler(_categoryRepository)
            .Handle(new UpdateCategoryCommand(category.Id, "Cheesecakes", null), TestContext.Current.CancellationToken));
    }
}

public class SetCategoryStatusCommandTests
{
    private readonly IRepository<Category> _categoryRepository = Substitute.For<IRepository<Category>>();

    [Fact]
    public async Task Handle_Deactivate_SetsIsActiveFalse()
    {
        var category = Category.Create("Pasteles");
        _categoryRepository.FindAsync(category.Id, Arg.Any<CancellationToken>())
            .Returns(category);

        var result = await new SetCategoryStatusCommandHandler(_categoryRepository)
            .Handle(new SetCategoryStatusCommand(category.Id, false), TestContext.Current.CancellationToken);

        Assert.False(result.IsActive);
    }
}
