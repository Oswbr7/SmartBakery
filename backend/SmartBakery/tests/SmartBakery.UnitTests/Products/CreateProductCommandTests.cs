using NSubstitute;
using SmartBakery.Application.Common.Exceptions;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Application.Products.Commands;
using SmartBakery.Domain.Entities;

namespace SmartBakery.UnitTests.Products;

public class CreateProductCommandValidatorTests
{
    private readonly CreateProductCommandValidator _validator = new();

    [Fact]
    public void ValidCommand_HasNoErrors()
    {
        var result = _validator.Validate(new CreateProductCommand(Guid.NewGuid(), "Pastel de Chocolate", "Descripción", 350.00m));

        Assert.Empty(result.Errors);
    }

    [Fact]
    public void EmptyCategoryId_HasError()
    {
        var result = _validator.Validate(new CreateProductCommand(Guid.Empty, "Pastel", null, 350.00m));

        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateProductCommand.CategoryId));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void EmptyName_HasError(string name)
    {
        var result = _validator.Validate(new CreateProductCommand(Guid.NewGuid(), name, null, 350.00m));

        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateProductCommand.Name));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public void NonPositivePrice_HasError(decimal price)
    {
        var result = _validator.Validate(new CreateProductCommand(Guid.NewGuid(), "Pastel", null, price));

        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateProductCommand.Price));
    }
}

public class CreateProductCommandHandlerTests
{
    private readonly IRepository<Product> _productRepository = Substitute.For<IRepository<Product>>();
    private readonly IRepository<Category> _categoryRepository = Substitute.For<IRepository<Category>>();

    [Fact]
    public async Task Handle_CategoryDoesNotExist_ThrowsNotFoundException()
    {
        var categoryId = Guid.NewGuid();
        _categoryRepository.FindAsync(categoryId, Arg.Any<CancellationToken>())
            .Returns((Category?)null);

        var handler = new CreateProductCommandHandler(_productRepository, _categoryRepository);

        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(
            new CreateProductCommand(categoryId, "Pastel", null, 350.00m),
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Handle_ValidCommand_CreatesAndPersistsProduct()
    {
        var category = Category.Create("Pasteles", "Pasteles completos");
        _categoryRepository.FindAsync(category.Id, Arg.Any<CancellationToken>())
            .Returns(category);

        var handler = new CreateProductCommandHandler(_productRepository, _categoryRepository);

        var result = await handler.Handle(
            new CreateProductCommand(category.Id, "Pastel de Chocolate", "Pastel de chocolate", 350.00m),
            TestContext.Current.CancellationToken);

        Assert.Equal("Pastel de Chocolate", result.Name);
        Assert.Equal(350.00m, result.Price);
        Assert.Equal(category.Id, result.CategoryId);
        Assert.Equal("Pasteles", result.CategoryName);
        Assert.True(result.IsActive);

        _productRepository.Received(1).Add(Arg.Is<Product>(p => p.Name == "Pastel de Chocolate"));
        await _productRepository.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
