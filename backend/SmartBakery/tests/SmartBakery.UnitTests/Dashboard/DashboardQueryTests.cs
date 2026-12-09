using NSubstitute;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Application.Dashboard.Queries;
using SmartBakery.Domain.Entities;

namespace SmartBakery.UnitTests.Dashboard;

public class DashboardQueryTests
{
    private readonly IRepository<Sale> _saleRepository = Substitute.For<IRepository<Sale>>();
    private readonly IRepository<Product> _productRepository = Substitute.For<IRepository<Product>>();

    private static void SetupList(
        IRepository<Sale> repo,
        IReadOnlyList<Sale> sales,
        System.Linq.Expressions.Expression<Func<Sale, object?>>[]? includes = null) =>
        repo.ListAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<Sale, bool>>>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<System.Linq.Expressions.Expression<Func<Sale, object?>>[]>())
            .Returns(call =>
            {
                // El handler depende de que la base filtre por el predicado;
                // el mock aplica el predicado real sobre la lista en memoria.
                var predicate = call.ArgAt<System.Linq.Expressions.Expression<Func<Sale, bool>>>(0).Compile();
                return (IReadOnlyList<Sale>)sales.Where(predicate).ToList();
            });

    private static (Category Category, Product Product) CreateProduct(string categoryName, string productName, decimal price)
    {
        var category = Category.Create(categoryName);
        var product = Product.Create(category.Id, productName, null, price);
        typeof(Product).GetProperty(nameof(Product.Category))!.SetValue(product, category);
        return (category, product);
    }

    private static Sale CreateSale(DateTime saleDate, params (Product Product, int Quantity)[] lines)
    {
        var saleLines = lines.Select(l => new SaleLine(l.Product, l.Quantity)).ToList();
        return Sale.Create(Guid.NewGuid(), saleDate, saleLines);
    }

    [Fact]
    public async Task Summary_CountsTodayAndMonth_RevenueAndProducts()
    {
        var today = DateTime.UtcNow.Date;
        var thisMonth = new DateTime(today.Year, today.Month, 1, 0, 0, 0, DateTimeKind.Utc);

        var (category, product) = CreateProduct("Pasteles", "Pastel de Chocolate", 350m);
        var sales = new List<Sale>
        {
            CreateSale(today.AddHours(10), (product, 2)),          // hoy: 700
            CreateSale(thisMonth.AddDays(1), (product, 1)),        // este mes
            CreateSale(today.AddDays(-40), (product, 1)),          // fuera del mes
        };

        SetupList(_saleRepository, sales);
        _productRepository.CountAsync(Arg.Any<System.Linq.Expressions.Expression<Func<Product, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(1);

        var result = await new GetDashboardSummaryQueryHandler(_saleRepository, _productRepository)
            .Handle(new GetDashboardSummaryQuery(), TestContext.Current.CancellationToken);

        Assert.Equal(1, result.SalesToday);
        Assert.Equal(700m, result.RevenueToday);
        Assert.Equal(2, result.SalesThisMonth);
        Assert.Equal(1050m, result.RevenueThisMonth);
        Assert.Equal(1, result.ActiveProducts);
    }

    [Fact]
    public async Task SalesOverTime_GroupsByDay_QuantityAndRevenue()
    {
        var day1 = DateTime.UtcNow.Date.AddDays(-1);
        var day2 = DateTime.UtcNow.Date;

        var (_, product) = CreateProduct("Pasteles", "Pastel", 100m);
        var sales = new List<Sale>
        {
            CreateSale(day1.AddHours(9), (product, 2)),   // día -1: 2 unidades, 200
            CreateSale(day1.AddHours(18), (product, 1)),  // día -1: +1, +100
            CreateSale(day2.AddHours(12), (product, 5)),  // hoy: 5, 500
        };

        SetupList(_saleRepository, sales);

        var result = await new GetSalesOverTimeQueryHandler(_saleRepository)
            .Handle(new GetSalesOverTimeQuery(), TestContext.Current.CancellationToken);

        Assert.Equal(2, result.Count);
        Assert.Equal(3, result[0].Quantity);
        Assert.Equal(300m, result[0].Revenue);
        Assert.Equal(DateOnly.FromDateTime(day2), result[1].Date);
        Assert.Equal(5, result[1].Quantity);
        Assert.Equal(500m, result[1].Revenue);
    }

    [Fact]
    public async Task TopProducts_OrdersByQuantity_TakesLimit()
    {
        var (_, cake) = CreateProduct("Pasteles", "Pastel de Chocolate", 350m);
        var (_, cookie) = CreateProduct("Galletas", "Galleta de Chispas", 25m);

        var sales = new List<Sale>
        {
            CreateSale(DateTime.UtcNow, (cake, 10), (cookie, 4)),
            CreateSale(DateTime.UtcNow.AddHours(-2), (cookie, 20)),
        };

        SetupList(_saleRepository, sales);
        _productRepository.ListAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<Product, bool>>>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<System.Linq.Expressions.Expression<Func<Product, object?>>[]>())
            .Returns([cake, cookie]);

        var result = await new GetTopProductsQueryHandler(_saleRepository, _productRepository)
            .Handle(new GetTopProductsQuery(Limit: 1), TestContext.Current.CancellationToken);

        Assert.Single(result);
        Assert.Equal("Galleta de Chispas", result[0].ProductName);
        Assert.Equal(24, result[0].QuantitySold);
    }

    [Fact]
    public async Task SalesByCategory_AggregatesQuantityAndRevenue()
    {
        var (category, cake) = CreateProduct("Pasteles", "Pastel de Chocolate", 350m);
        var (_, cookie) = CreateProduct("Galletas", "Galleta de Chispas", 25m);

        var sales = new List<Sale>
        {
            CreateSale(DateTime.UtcNow, (cake, 2)),   // Pasteles: 2, 700
            CreateSale(DateTime.UtcNow, (cookie, 4)),  // Galletas: 4, 100
        };

        SetupList(_saleRepository, sales);
        _productRepository.ListAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<Product, bool>>>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<System.Linq.Expressions.Expression<Func<Product, object?>>[]>())
            .Returns([cake, cookie]);

        var result = await new GetSalesByCategoryQueryHandler(_saleRepository, _productRepository)
            .Handle(new GetSalesByCategoryQuery(), TestContext.Current.CancellationToken);

        Assert.Equal(2, result.Count);
        Assert.Equal("Pasteles", result[0].CategoryName);   // ordenado por revenue
        Assert.Equal(2, result[0].QuantitySold);
        Assert.Equal(700m, result[0].Revenue);
        Assert.Equal(category.Id, result[0].CategoryId);
        Assert.Equal(4, result[1].QuantitySold);
        Assert.Equal(100m, result[1].Revenue);
    }
}
