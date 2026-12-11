using NSubstitute;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Application.Products.Queries;
using SmartBakery.Application.Sales.Queries;
using SmartBakery.Domain.Entities;

namespace SmartBakery.UnitTests.Products;

public class GetProductsQueryTests
{
    private readonly IRepository<Product> _productRepository = Substitute.For<IRepository<Product>>();

    private static (Category Category, Product Product) CreateProduct(string categoryName, string name, bool active)
    {
        var category = Category.Create(categoryName);
        var product = Product.Create(category.Id, name, null, 100m);
        if (!active) product.Deactivate();
        typeof(Product).GetProperty(nameof(Product.Category))!.SetValue(product, category);
        return (category, product);
    }

    private void SetupPage(IReadOnlyList<(Category Category, Product Product)> catalog)
    {
        _productRepository.PageAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<Product, bool>>>(),
                Arg.Any<System.Linq.Expressions.Expression<Func<Product, string>>>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<bool>(),
                Arg.Any<System.Linq.Expressions.Expression<Func<Product, object?>>[]>())
            .Returns(call =>
            {
                var predicate = call.ArgAt<System.Linq.Expressions.Expression<Func<Product, bool>>>(0).Compile();
                var page = call.ArgAt<int>(2);
                var pageSize = call.ArgAt<int>(3);
                var filtered = catalog.Select(x => x.Product).Where(predicate).ToList();
                return ((IReadOnlyList<Product>)filtered.Skip((page - 1) * pageSize).Take(pageSize).ToList(), filtered.Count);
            });
    }

    [Fact]
    public async Task GetProducts_FiltersByCategoryAndActiveState_AndPaginates()
    {
        var (pasteles, p1) = CreateProduct("Pasteles", "Pastel de Chocolate", active: true);
        var (_, p2) = CreateProduct("Pasteles", "Pastel de Fresa", active: false);
        var (galletas, g1) = CreateProduct("Galletas", "Galleta de Chispas", active: true);
        SetupPage([(pasteles, p1), (pasteles, p2), (galletas, g1)]);

        var handler = new GetProductsQueryHandler(_productRepository);

        var result = await handler.Handle(
            new GetProductsQuery(Page: 1, PageSize: 1, CategoryId: pasteles.Id, IsActive: true),
            TestContext.Current.CancellationToken);

        Assert.Single(result.Items);
        Assert.Equal(p1.Name, result.Items[0].Name);
        Assert.Equal("Pasteles", result.Items[0].CategoryName);
        Assert.Equal(1, result.TotalItems);
        Assert.Equal(1, result.TotalPages);
    }

    [Fact]
    public async Task GetProducts_Pagination_ReportsTotalPages()
    {
        var catalog = Enumerable.Range(1, 5)
            .Select(i => CreateProduct("Pasteles", $"Pastel {i}", active: true))
            .ToList();
        SetupPage(catalog);

        var result = await new GetProductsQueryHandler(_productRepository)
            .Handle(new GetProductsQuery(Page: 2, PageSize: 2), TestContext.Current.CancellationToken);

        Assert.Equal(2, result.Items.Count);
        Assert.Equal(5, result.TotalItems);
        Assert.Equal(3, result.TotalPages);
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public async Task GetProducts_InvalidPagination_ThrowsValidationError(int page, int pageSize)
    {
        var result = await new GetProductsQueryValidator().ValidateAsync(
            new GetProductsQuery(page, pageSize), TestContext.Current.CancellationToken);

        Assert.False(result.IsValid);
    }
}

public class GetSalesQueryTests
{
    [Fact]
    public async Task GetSales_FiltersByDateRange_WithoutOverlappingDays()
    {
        var repo = Substitute.For<IRepository<Sale>>();
        var product = Product.Create(Guid.NewGuid(), "Pastel", null, 100m);
        var d1 = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        var d2 = new DateTime(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);
        var d3 = new DateTime(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc);
        var sales = new[]
        {
            Sale.Create(Guid.NewGuid(), d1, [new SaleLine(product, 1)]),
            Sale.Create(Guid.NewGuid(), d2, [new SaleLine(product, 2)]),
            Sale.Create(Guid.NewGuid(), d3, [new SaleLine(product, 3)]),
        };

        repo.PageAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<Sale, bool>>>(),
                Arg.Any<System.Linq.Expressions.Expression<Func<Sale, DateTime>>>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<bool>(),
                Arg.Any<System.Linq.Expressions.Expression<Func<Sale, object?>>[]>())
            .Returns(call =>
            {
                var predicate = call.ArgAt<System.Linq.Expressions.Expression<Func<Sale, bool>>>(0).Compile();
                var filtered = sales.Where(predicate).ToList();
                return ((IReadOnlyList<Sale>)filtered, filtered.Count);
            });

        var result = await new GetSalesQueryHandler(repo).Handle(
            new GetSalesQuery(From: d2, To: d3), TestContext.Current.CancellationToken);

        Assert.Equal(2, result.TotalItems);
    }

    [Fact]
    public async Task GetSales_FromAfterTo_FailsValidation()
    {
        var result = await new GetSalesQueryValidator().ValidateAsync(
            new GetSalesQuery(From: DateTime.UtcNow, To: DateTime.UtcNow.AddDays(-1)),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsValid);
    }
}
