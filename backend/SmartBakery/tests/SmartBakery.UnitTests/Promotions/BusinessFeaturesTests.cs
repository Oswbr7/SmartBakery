using NSubstitute;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Application.Promotions;
using SmartBakery.Application.Products.Commands;
using SmartBakery.Application.Sales.Commands;
using SmartBakery.Domain.Entities;

namespace SmartBakery.UnitTests.Promotions;

public class BusinessFeaturesTests
{
    [Fact]
    public async Task CreateSale_AppliesBestActivePromotion_WhenNoManualDiscount()
    {
        var product = Product.Create(Guid.NewGuid(), "Pastel", null, 200m);
        var promo10 = Promotion.Create("10%", null, 10m, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31));
        var promo20 = Promotion.Create("20%", null, 20m, new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 20));

        var saleRepo = Substitute.For<IRepository<Sale>>();
        var productRepo = Substitute.For<IRepository<Product>>();
        var promoRepo = Substitute.For<IRepository<Promotion>>();
        productRepo.ListAsync(Arg.Any<System.Linq.Expressions.Expression<Func<Product, bool>>>(), Arg.Any<CancellationToken>())
            .Returns([product]);
        promoRepo.ListAsync(Arg.Any<System.Linq.Expressions.Expression<Func<Promotion, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var pred = call.ArgAt<System.Linq.Expressions.Expression<Func<Promotion, bool>>>(0).Compile();
                return (IReadOnlyList<Promotion>)new[] { promo10, promo20 }.Where(pred).ToList();
            });

        var result = await new CreateSaleCommandHandler(saleRepo, productRepo, promoRepo).Handle(
            new CreateSaleCommand(Guid.NewGuid(), new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc),
                [new CreateSaleItemRequest(product.Id, 2)]),
            TestContext.Current.CancellationToken);

        Assert.Equal(400m, result.Subtotal);
        Assert.Equal(80m, result.DiscountAmount);   // 20% de 400, no 10%
        Assert.Equal(320m, result.TotalAmount);
        Assert.Equal(promo20.Id, result.PromotionId);
    }

    [Fact]
    public async Task CreateSale_ManualDiscount_TakesPriorityOverPromotion()
    {
        var product = Product.Create(Guid.NewGuid(), "Pastel", null, 200m);
        var saleRepo = Substitute.For<IRepository<Sale>>();
        var productRepo = Substitute.For<IRepository<Product>>();
        var promoRepo = Substitute.For<IRepository<Promotion>>();
        productRepo.ListAsync(Arg.Any<System.Linq.Expressions.Expression<Func<Product, bool>>>(), Arg.Any<CancellationToken>())
            .Returns([product]);

        var result = await new CreateSaleCommandHandler(saleRepo, productRepo, promoRepo).Handle(
            new CreateSaleCommand(Guid.NewGuid(), DateTime.UtcNow, [new CreateSaleItemRequest(product.Id, 2)], DiscountAmount: 15m),
            TestContext.Current.CancellationToken);

        Assert.Equal(15m, result.DiscountAmount);
        Assert.Null(result.PromotionId);
    }

    [Fact]
    public async Task Promotion_OutsideDateRange_IsNotApplied()
    {
        var product = Product.Create(Guid.NewGuid(), "Pastel", null, 200m);
        var expired = Promotion.Create("Vieja", null, 50m, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 10));
        var saleRepo = Substitute.For<IRepository<Sale>>();
        var productRepo = Substitute.For<IRepository<Product>>();
        var promoRepo = Substitute.For<IRepository<Promotion>>();
        productRepo.ListAsync(Arg.Any<System.Linq.Expressions.Expression<Func<Product, bool>>>(), Arg.Any<CancellationToken>())
            .Returns([product]);
        promoRepo.ListAsync(Arg.Any<System.Linq.Expressions.Expression<Func<Promotion, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var pred = call.ArgAt<System.Linq.Expressions.Expression<Func<Promotion, bool>>>(0).Compile();
                return (IReadOnlyList<Promotion>)new[] { expired }.Where(pred).ToList();
            });

        var result = await new CreateSaleCommandHandler(saleRepo, productRepo, promoRepo).Handle(
            new CreateSaleCommand(Guid.NewGuid(), DateTime.UtcNow, [new CreateSaleItemRequest(product.Id, 1)]),
            TestContext.Current.CancellationToken);

        Assert.Equal(0m, result.DiscountAmount);
        Assert.Null(result.PromotionId);
    }

    [Fact]
    public async Task UpdateProduct_PriceChange_RecordsPriceHistory()
    {
        var category = Category.Create("Pasteles");
        var product = Product.Create(category.Id, "Pastel", null, 300m);
        var productRepo = Substitute.For<IRepository<Product>>();
        var categoryRepo = Substitute.For<IRepository<Category>>();
        var historyRepo = Substitute.For<IRepository<ProductPriceHistory>>();
        productRepo.FindAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);
        categoryRepo.FindAsync(category.Id, Arg.Any<CancellationToken>()).Returns(category);

        await new UpdateProductCommandHandler(productRepo, categoryRepo, historyRepo).Handle(
            new UpdateProductCommand(product.Id, category.Id, "Pastel", null, 350m),
            TestContext.Current.CancellationToken);

        historyRepo.Received(1).Add(Arg.Is<ProductPriceHistory>(h => h.OldPrice == 300m && h.NewPrice == 350m));
    }

    [Fact]
    public async Task UpdateProduct_SamePrice_DoesNotRecordHistory()
    {
        var category = Category.Create("Pasteles");
        var product = Product.Create(category.Id, "Pastel", null, 300m);
        var productRepo = Substitute.For<IRepository<Product>>();
        var categoryRepo = Substitute.For<IRepository<Category>>();
        var historyRepo = Substitute.For<IRepository<ProductPriceHistory>>();
        productRepo.FindAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);
        categoryRepo.FindAsync(category.Id, Arg.Any<CancellationToken>()).Returns(category);

        await new UpdateProductCommandHandler(productRepo, categoryRepo, historyRepo).Handle(
            new UpdateProductCommand(product.Id, category.Id, "Pastel editado", null, 300m),
            TestContext.Current.CancellationToken);

        historyRepo.DidNotReceive().Add(Arg.Any<ProductPriceHistory>());
    }
}
