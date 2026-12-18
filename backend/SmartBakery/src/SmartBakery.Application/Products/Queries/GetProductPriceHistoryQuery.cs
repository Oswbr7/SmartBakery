using MediatR;
using SmartBakery.Application.Common.Exceptions;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Domain.Entities;

namespace SmartBakery.Application.Products.Queries;

public sealed record ProductPriceHistoryDto(Guid Id, decimal OldPrice, decimal NewPrice, DateTime ChangedAt);

public sealed record GetProductPriceHistoryQuery(Guid ProductId)
    : IRequest<IReadOnlyList<ProductPriceHistoryDto>>;

public sealed class GetProductPriceHistoryQueryHandler(
    IRepository<Product> productRepository,
    IRepository<ProductPriceHistory> historyRepository)
    : IRequestHandler<GetProductPriceHistoryQuery, IReadOnlyList<ProductPriceHistoryDto>>
{
    public async Task<IReadOnlyList<ProductPriceHistoryDto>> Handle(GetProductPriceHistoryQuery request, CancellationToken cancellationToken)
    {
        _ = await productRepository.FindAsync(request.ProductId, cancellationToken)
            ?? throw new NotFoundException(nameof(Product), request.ProductId);

        var entries = await historyRepository.ListAsync(h => h.ProductId == request.ProductId, cancellationToken);
        return [.. entries.OrderByDescending(h => h.ChangedAt)
            .Select(h => new ProductPriceHistoryDto(h.Id, h.OldPrice, h.NewPrice, h.ChangedAt))];
    }
}
