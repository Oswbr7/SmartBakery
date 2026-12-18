using FluentValidation;
using MediatR;
using SmartBakery.Application.Common.Exceptions;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Domain.Common;
using SmartBakery.Domain.Entities;

namespace SmartBakery.Application.Sales.Commands;

public sealed record CreateSaleItemRequest(Guid ProductId, int Quantity, decimal DiscountAmount = 0);

/// <summary>
/// Registra una venta. El backend es la única fuente de verdad para los
/// cálculos monetarios: el frontend solo envía productos y cantidades.
/// </summary>
public sealed record CreateSaleCommand(
    Guid UserId,
    DateTime SaleDate,
    IReadOnlyList<CreateSaleItemRequest> Items,
    decimal DiscountAmount = 0,
    Guid? PromotionId = null)
    : IRequest<SaleDto>;

public sealed class CreateSaleCommandValidator : AbstractValidator<CreateSaleCommand>
{
    public CreateSaleCommandValidator()
    {
        RuleFor(c => c.UserId).NotEmpty();
        RuleFor(c => c.SaleDate).NotEmpty();
        RuleFor(c => c.Items).NotEmpty();
        RuleFor(c => c.DiscountAmount).GreaterThanOrEqualTo(0);

        RuleForEach(c => c.Items).ChildRules(item =>
        {
            item.RuleFor(i => i.ProductId).NotEmpty();
            item.RuleFor(i => i.Quantity).GreaterThan(0);
            item.RuleFor(i => i.DiscountAmount).GreaterThanOrEqualTo(0);
        });
    }
}

public sealed class CreateSaleCommandHandler(
    IRepository<Sale> saleRepository,
    IRepository<Product> productRepository,
    IRepository<Promotion> promotionRepository)
    : IRequestHandler<CreateSaleCommand, SaleDto>
{
    public async Task<SaleDto> Handle(CreateSaleCommand request, CancellationToken cancellationToken)
    {
        var productIds = request.Items.Select(i => i.ProductId).ToList();
        var products = await productRepository.ListAsync(p => productIds.Contains(p.Id), cancellationToken);

        // Si algún producto no existe, es un error del cliente (404), no
        // un NullReferenceException a mitad del cálculo.
        var missingIds = productIds.Except(products.Select(p => p.Id)).ToList();
        if (missingIds.Count > 0)
            throw new NotFoundException(nameof(Product), string.Join(", ", missingIds));

        // SaleLine recibe el Product completo: SaleItem copia su precio actual
        // y la venta histórica queda protegida ante futuros cambios de precio.
        var lines = request.Items
            .Select(i => new SaleLine(products.First(p => p.Id == i.ProductId), i.Quantity, i.DiscountAmount))
            .ToList();

        // Descuento manual explícito tiene prioridad; si es 0, se auto-aplica
        // la mejor promoción activa vigente en la fecha de la venta.
        var discountAmount = request.DiscountAmount;
        Guid? appliedPromotionId = null;
        string? promotionName = null;

        if (discountAmount == 0)
        {
            var saleDay = DateOnly.FromDateTime(request.SaleDate);
            var promo = await ResolvePromotionAsync(request.PromotionId, saleDay, cancellationToken);
            if (promo is not null)
            {
                var netSubtotal = lines.Sum(l =>
                    Math.Round(l.Quantity * l.Product.Price - l.DiscountAmount, 2, MidpointRounding.AwayFromZero));
                discountAmount = Math.Round(netSubtotal * promo.DiscountPercentage / 100m, 2, MidpointRounding.AwayFromZero);
                appliedPromotionId = promo.Id;
                promotionName = promo.Name;
            }
        }

        var sale = Sale.Create(request.UserId, request.SaleDate, lines, discountAmount, appliedPromotionId);

        // Descontar del stock las unidades vendidas.
        foreach (var line in lines)
        {
            line.Product.AdjustStock(-line.Quantity);
            productRepository.Update(line.Product);
        }

        saleRepository.Add(sale);
        await saleRepository.SaveChangesAsync(cancellationToken);

        var productNames = products.ToDictionary(p => p.Id, p => p.Name);
        return SaleDto.FromEntity(sale, productNames, promotionName);
    }

    private async Task<Promotion?> ResolvePromotionAsync(Guid? promotionId, DateOnly saleDay, CancellationToken ct)
    {
        if (promotionId is not null)
        {
            var selected = await promotionRepository.FindAsync(promotionId.Value, ct)
                ?? throw new NotFoundException(nameof(Promotion), promotionId.Value);
            if (!selected.IsApplicableOn(saleDay))
                throw new DomainException($"Promotion '{selected.Name}' is not active on {saleDay}.");
            return selected;
        }

        var candidates = await promotionRepository.ListAsync(
            p => p.IsActive && p.StartDate <= saleDay && p.EndDate >= saleDay, ct);
        return candidates.OrderByDescending(p => p.DiscountPercentage).FirstOrDefault();
    }
}
