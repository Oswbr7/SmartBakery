using MediatR;
using SmartBakery.Application.Common.Exceptions;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Domain.Entities;

namespace SmartBakery.Application.Sales.Queries;

public sealed record GetSaleByIdQuery(Guid Id) : IRequest<SaleDto>;

public sealed class GetSaleByIdQueryHandler(
    IRepository<Sale> saleRepository,
    IRepository<Product> productRepository,
    IRepository<Promotion> promotionRepository)
    : IRequestHandler<GetSaleByIdQuery, SaleDto>
{
    public async Task<SaleDto> Handle(GetSaleByIdQuery request, CancellationToken cancellationToken)
    {
        var sale = await saleRepository.FindAsync(request.Id, cancellationToken, s => s.Items)
            ?? throw new NotFoundException(nameof(Sale), request.Id);

        // Los items solo guardan ProductId; los nombres se resuelven con una
        // consulta aparte en lugar de un include anidado (Items.Product).
        var productIds = sale.Items.Select(i => i.ProductId).ToList();
        var products = await productRepository.ListAsync(p => productIds.Contains(p.Id), cancellationToken);

        string? promotionName = null;
        if (sale.PromotionId is not null)
        {
            promotionName = (await promotionRepository.FindAsync(sale.PromotionId.Value, cancellationToken))?.Name;
        }

        return SaleDto.FromEntity(sale, products.ToDictionary(p => p.Id, p => p.Name), promotionName);
    }
}
