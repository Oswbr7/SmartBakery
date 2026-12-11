using SmartBakery.Domain.Common;
using SmartBakery.Domain.Entities;
using SmartBakery.Domain.Enums;

namespace SmartBakery.UnitTests.Domain;

public class ProductDomainTests
{
    private static readonly Guid CategoryId = Guid.NewGuid();

    [Fact]
    public void Create_TrimsName_AndActivates()
    {
        var product = Product.Create(CategoryId, "  Pastel de Chocolate  ", null, 350.00m);

        Assert.Equal("Pastel de Chocolate", product.Name);
        Assert.True(product.IsActive);
        Assert.NotEqual(Guid.Empty, product.Id);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Create_InvalidPrice_Throws(decimal price)
    {
        Assert.Throws<DomainException>(() => Product.Create(CategoryId, "Pastel", null, price));
    }

    [Fact]
    public void Create_PriceWithMoreThanTwoDecimals_Throws()
    {
        Assert.Throws<DomainException>(() => Product.Create(CategoryId, "Pastel", null, 10.555m));
    }

    [Fact]
    public void Create_NameExceedingMaxLength_Throws()
    {
        Assert.Throws<DomainException>(() => Product.Create(CategoryId, new string('a', 151), null, 100m));
    }

    [Fact]
    public void ChangePrice_UpdatesPrice_WhileDeactivateKeepsData()
    {
        var product = Product.Create(CategoryId, "Pastel", null, 350m);
        product.ChangePrice(380m);
        product.Deactivate();

        Assert.Equal(380m, product.Price);
        Assert.False(product.IsActive);
    }
}

public class SaleDomainTests
{
    private static readonly Guid UserId = Guid.NewGuid();

    private static Product Cake(decimal price = 350m) =>
        Product.Create(Guid.NewGuid(), "Pastel de Chocolate", null, price);

    [Fact]
    public void Create_EmptyItems_Throws()
    {
        Assert.Throws<DomainException>(() => Sale.Create(UserId, DateTime.UtcNow, []));
    }

    [Fact]
    public void Create_NonUtcSaleDate_Throws()
    {
        var localDate = new DateTime(2026, 12, 10, 10, 0, 0, DateTimeKind.Unspecified);

        Assert.Throws<DomainException>(() => Sale.Create(UserId, localDate, [new SaleLine(Cake(), 1)]));
    }

    [Fact]
    public void Create_DuplicateProduct_Throws()
    {
        var cake = Cake();
        var lines = new[] { new SaleLine(cake, 1), new SaleLine(cake, 2) };

        Assert.Throws<DomainException>(() => Sale.Create(UserId, DateTime.UtcNow, lines));
    }

    [Fact]
    public void Create_DiscountGreaterThanSubtotal_Throws()
    {
        Assert.Throws<DomainException>(() =>
            Sale.Create(UserId, DateTime.UtcNow, [new SaleLine(Cake(), 1)], discountAmount: 500m));
    }

    [Fact]
    public void Create_InactiveProduct_Throws()
    {
        var cake = Cake();
        cake.Deactivate();

        Assert.Throws<DomainException>(() => Sale.Create(UserId, DateTime.UtcNow, [new SaleLine(cake, 1)]));
    }

    [Fact]
    public void SaleItem_CopiesUnitPrice_AndHistoricalPriceSurvivesPriceChange()
    {
        var cake = Cake(350m);
        var sale = Sale.Create(UserId, DateTime.UtcNow, [new SaleLine(cake, 2, DiscountAmount: 20m)]);

        // El precio del producto sube después de la venta.
        cake.ChangePrice(400m);

        var item = sale.Items.Single();
        Assert.Equal(350m, item.UnitPrice);
        // Subtotal del item = bruto - descuento del item; Sale.Subtotal suma esos subtotales netos.
        Assert.Equal(700m, item.Quantity * item.UnitPrice);
        Assert.Equal(20m, item.DiscountAmount);
        Assert.Equal(680m, item.Subtotal);
        Assert.Equal(680m, sale.Subtotal);
        Assert.Equal(680m, sale.TotalAmount);
    }

    [Fact]
    public void SaleItem_ZeroQuantity_Throws()
    {
        Assert.Throws<DomainException>(() => Sale.Create(UserId, DateTime.UtcNow, [new SaleLine(Cake(), 0)]));
    }
}

public class ModelVersionDomainTests
{
    private static ModelVersion Candidate() =>
        ModelVersion.Create("v1", "random_forest", "sales", "models/model_v1.joblib", DateTime.UtcNow);

    [Fact]
    public void Lifecycle_CandidateToProductionToRetired()
    {
        var model = Candidate();
        Assert.Equal(ModelStatus.Candidate, model.Status);

        model.Promote();
        Assert.True(model.IsProduction);

        model.Retire();
        Assert.Equal(ModelStatus.Retired, model.Status);
        Assert.False(model.IsProduction);
    }

    [Fact]
    public void RetiredModel_CannotBePromotedAgain()
    {
        var model = Candidate();
        model.Promote();
        model.Retire();

        Assert.Throws<DomainException>(() => model.Promote());
    }

    [Fact]
    public void RejectedCandidate_CannotBeRejectedFromProduction()
    {
        var model = Candidate();
        model.Promote();

        Assert.Throws<DomainException>(() => model.Reject());
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(-5.0)]
    public void RecordMetrics_NegativeValues_Throws(double invalid)
    {
        var model = Candidate();
        Assert.Throws<DomainException>(() => model.RecordMetrics(invalid, 3.0, 0.5));
    }
}

public class UserDomainTests
{
    [Fact]
    public void Create_NormalizesEmailToLowercase()
    {
        var user = User.Create("ana", "Ana@SmartBakery.Local", "hash", Guid.NewGuid());

        Assert.Equal("ana@smartbakery.local", user.Email);
        Assert.True(user.IsActive);
    }

    [Fact]
    public void Create_InvalidEmail_Throws()
    {
        Assert.Throws<DomainException>(() => User.Create("ana", "correo-sin-arroba", "hash", Guid.NewGuid()));
    }

    [Fact]
    public void Deactivate_SetsInactive()
    {
        var user = User.Create("ana", "ana@smartbakery.local", "hash", Guid.NewGuid());
        user.Deactivate();

        Assert.False(user.IsActive);
    }
}

public class ExperimentDomainTests
{
    [Fact]
    public void Create_ZeroRows_Throws()
    {
        Assert.Throws<DomainException>(() =>
            Experiment.Create("exp", "sha256:abc", 0, "random_forest", "[]", "{}", "{}"));
    }

    [Fact]
    public void Create_EmptyJsonDefaultsToValidJson()
    {
        var exp = Experiment.Create("exp", "sha256:abc", 100, "random_forest", "", "", "");

        Assert.Equal("[]", exp.FeaturesJson);
        Assert.Equal("{}", exp.HyperparametersJson);
        Assert.Equal("{}", exp.MetricsJson);
    }
}
