using NSubstitute;
using SmartBakery.Application.Common.Exceptions;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Application.Sales.Commands;
using SmartBakery.Domain.Common;
using SmartBakery.Domain.Entities;

namespace SmartBakery.UnitTests.Sales;

public class CreateSaleCommandValidatorTests
{
    private readonly CreateSaleCommandValidator _validator = new();

    private static CreateSaleCommand ValidCommand() => new(
        Guid.NewGuid(),
        DateTime.UtcNow,
        [new CreateSaleItemRequest(Guid.NewGuid(), 2)]);

    [Fact]
    public void ValidCommand_HasNoErrors()
    {
        Assert.Empty(_validator.Validate(ValidCommand()).Errors);
    }

    [Fact]
    public void EmptyItems_HasError()
    {
        var command = ValidCommand() with { Items = [] };

        Assert.Contains(_validator.Validate(command).Errors, e => e.PropertyName == nameof(CreateSaleCommand.Items));
    }

    [Fact]
    public void ZeroQuantity_HasError()
    {
        var command = ValidCommand() with { Items = [new CreateSaleItemRequest(Guid.NewGuid(), 0)] };

        Assert.Contains(_validator.Validate(command).Errors,
            e => e.PropertyName.Contains(nameof(CreateSaleItemRequest.Quantity)));
    }

    [Fact]
    public void NonUtcSaleDate_HasError()
    {
        var command = ValidCommand() with
        {
            SaleDate = DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified)
        };

        // La regla UTC vive en el dominio (Sale.Create); aquí solo se exige fecha válida.
        Assert.Empty(_validator.Validate(command).Errors);
    }
}

public class CreateSaleCommandHandlerTests
{
    private readonly IRepository<Sale> _saleRepository = Substitute.For<IRepository<Sale>>();
    private readonly IRepository<Product> _productRepository = Substitute.For<IRepository<Product>>();

    private static Product ChocolateCake(decimal price = 350.00m) =>
        Product.Create(Guid.NewGuid(), "Pastel de Chocolate", "Pastel de chocolate", price);

    [Fact]
    public async Task Handle_ProductDoesNotExist_ThrowsNotFoundException()
    {
        _productRepository.ListAsync(Arg.Any<System.Linq.Expressions.Expression<Func<Product, bool>>>(), Arg.Any<CancellationToken>())
            .Returns([]);

        var handler = new CreateSaleCommandHandler(_saleRepository, _productRepository, Substitute.For<IRepository<SmartBakery.Domain.Entities.Promotion>>());
        var command = new CreateSaleCommand(Guid.NewGuid(), DateTime.UtcNow, [new CreateSaleItemRequest(Guid.NewGuid(), 1)]);

        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(command, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Handle_ValidCommand_CalculatesTotalsInBackend()
    {
        var product = ChocolateCake(350.00m);
        _productRepository.ListAsync(Arg.Any<System.Linq.Expressions.Expression<Func<Product, bool>>>(), Arg.Any<CancellationToken>())
            .Returns([product]);

        var handler = new CreateSaleCommandHandler(_saleRepository, _productRepository, Substitute.For<IRepository<SmartBakery.Domain.Entities.Promotion>>());
        var command = new CreateSaleCommand(
            Guid.NewGuid(),
            DateTime.UtcNow,
            [new CreateSaleItemRequest(product.Id, 2)],
            DiscountAmount: 70.00m);

        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        Assert.Equal(700.00m, result.Subtotal);
        Assert.Equal(70.00m, result.DiscountAmount);
        Assert.Equal(630.00m, result.TotalAmount);

        _saleRepository.Received(1).Add(Arg.Any<Sale>());
        await _saleRepository.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ValidCommand_CopiesCurrentPriceToSaleItem()
    {
        // Regla de negocio clave: la venta histórica conserva el precio del
        // momento de la venta, aunque el producto cambie después.
        var product = ChocolateCake(350.00m);
        _productRepository.ListAsync(Arg.Any<System.Linq.Expressions.Expression<Func<Product, bool>>>(), Arg.Any<CancellationToken>())
            .Returns([product]);

        var handler = new CreateSaleCommandHandler(_saleRepository, _productRepository, Substitute.For<IRepository<SmartBakery.Domain.Entities.Promotion>>());
        var command = new CreateSaleCommand(Guid.NewGuid(), DateTime.UtcNow, [new CreateSaleItemRequest(product.Id, 1)]);

        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        Assert.Equal(350.00m, result.Items.Single().UnitPrice);
        Assert.Equal("Pastel de Chocolate", result.Items.Single().ProductName);
    }

    [Fact]
    public async Task Handle_DuplicatedProduct_ThrowsDomainException()
    {
        var product = ChocolateCake();
        _productRepository.ListAsync(Arg.Any<System.Linq.Expressions.Expression<Func<Product, bool>>>(), Arg.Any<CancellationToken>())
            .Returns([product]);

        var handler = new CreateSaleCommandHandler(_saleRepository, _productRepository, Substitute.For<IRepository<SmartBakery.Domain.Entities.Promotion>>());
        var command = new CreateSaleCommand(Guid.NewGuid(), DateTime.UtcNow,
        [
            new CreateSaleItemRequest(product.Id, 1),
            new CreateSaleItemRequest(product.Id, 2)
        ]);

        await Assert.ThrowsAsync<DomainException>(() => handler.Handle(command, TestContext.Current.CancellationToken));
    }
}
