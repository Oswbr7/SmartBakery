using FluentValidation;
using MediatR;
using SmartBakery.Application.Common.Exceptions;
using SmartBakery.Application.Common.Interfaces;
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
    decimal DiscountAmount = 0)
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
    IRepository<Product> productRepository)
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

        var sale = Sale.Create(request.UserId, request.SaleDate, lines, request.DiscountAmount);

        saleRepository.Add(sale);
        await saleRepository.SaveChangesAsync(cancellationToken);

        var productNames = products.ToDictionary(p => p.Id, p => p.Name);
        return SaleDto.FromEntity(sale, productNames);
    }
}
