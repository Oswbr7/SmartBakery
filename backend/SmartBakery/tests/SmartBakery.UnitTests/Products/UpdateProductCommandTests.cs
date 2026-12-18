using NSubstitute;
using SmartBakery.Application.Common.Exceptions;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Application.Products.Commands;
using SmartBakery.Domain.Entities;

namespace SmartBakery.UnitTests.Products;

public class UpdateProductCommandTests
{
    private readonly IRepository<Product> _productRepository = Substitute.For<IRepository<Product>>();
    private readonly IRepository<Category> _categoryRepository = Substitute.For<IRepository<Category>>();

    private UpdateProductCommandHandler CreateHandler() =>
        new(_productRepository, _categoryRepository, Substitute.For<IRepository<SmartBakery.Domain.Entities.ProductPriceHistory>>());

    [Fact]
    public async Task Handle_ProductNotFound_ThrowsNotFoundException()
    {
        var id = Guid.NewGuid();
        _productRepository.FindAsync(id, Arg.Any<CancellationToken>())
            .Returns((Product?)null);

        await Assert.ThrowsAsync<NotFoundException>(() => CreateHandler().Handle(
            new UpdateProductCommand(id, Guid.NewGuid(), "Pastel", null, 100m),
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Handle_CategoryNotFound_ThrowsNotFoundException()
    {
        var categoryId = Guid.NewGuid();
        var product = Product.Create(Guid.NewGuid(), "Pastel", null, 100m);
        _productRepository.FindAsync(product.Id, Arg.Any<CancellationToken>())
            .Returns(product);
        _categoryRepository.FindAsync(categoryId, Arg.Any<CancellationToken>())
            .Returns((Category?)null);

        await Assert.ThrowsAsync<NotFoundException>(() => CreateHandler().Handle(
            new UpdateProductCommand(product.Id, categoryId, "Pastel", null, 100m),
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Handle_ValidCommand_UpdatesFieldsAndPrice()
    {
        var category = Category.Create("Pasteles");
        var product = Product.Create(category.Id, "Pastel de Chocolate", null, 350.00m);
        _productRepository.FindAsync(product.Id, Arg.Any<CancellationToken>())
            .Returns(product);
        _categoryRepository.FindAsync(category.Id, Arg.Any<CancellationToken>())
            .Returns(category);

        var result = await CreateHandler().Handle(
            new UpdateProductCommand(product.Id, category.Id, "Pastel Premium", "Nueva receta", 380.00m),
            TestContext.Current.CancellationToken);

        Assert.Equal("Pastel Premium", result.Name);
        Assert.Equal("Nueva receta", result.Description);
        Assert.Equal(380.00m, result.Price);
        Assert.Equal("Pasteles", result.CategoryName);

        await _productRepository.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}

public class SetProductStatusCommandTests
{
    private readonly IRepository<Product> _productRepository = Substitute.For<IRepository<Product>>();

    [Fact]
    public async Task Handle_Deactivate_SetsIsActiveFalse()
    {
        var category = Category.Create("Pasteles");
        var product = Product.Create(category.Id, "Pastel", null, 100m);

        // El handler carga el producto con include de Category; se asigna por
        // reflexión (setter privado de EF) para que el DTO tenga el nombre.
        typeof(Product).GetProperty(nameof(Product.Category))!.SetValue(product, category);

        _productRepository.FindAsync(product.Id, Arg.Any<CancellationToken>(), Arg.Any<System.Linq.Expressions.Expression<Func<Product, object?>>[]>())
            .Returns(product);

        var result = await new SetProductStatusCommandHandler(_productRepository)
            .Handle(new SetProductStatusCommand(product.Id, false), TestContext.Current.CancellationToken);

        Assert.False(result.IsActive);
        Assert.Equal("Pasteles", result.CategoryName);
    }
}
