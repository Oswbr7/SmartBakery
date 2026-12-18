using MediatR;
using SmartBakery.Application.Common.Exceptions;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Domain.Entities;

namespace SmartBakery.Application.Promotions;

public sealed record GetPromotionsQuery(bool? IsActive = null, DateOnly? Date = null)
    : IRequest<IReadOnlyList<PromotionDto>>;

public sealed record GetPromotionByIdQuery(Guid Id) : IRequest<PromotionDto>;

public sealed class PromotionQueryHandler(IRepository<Promotion> promotionRepository)
    :
    IRequestHandler<GetPromotionsQuery, IReadOnlyList<PromotionDto>>,
    IRequestHandler<GetPromotionByIdQuery, PromotionDto>
{
    public async Task<IReadOnlyList<PromotionDto>> Handle(GetPromotionsQuery request, CancellationToken ct)
    {
        var promos = await promotionRepository.ListAsync(
            p => (request.IsActive == null || p.IsActive == request.IsActive) &&
                 (request.Date == null || (p.IsActive && p.StartDate <= request.Date && p.EndDate >= request.Date)),
            ct);
        return [.. promos.OrderByDescending(p => p.DiscountPercentage).ThenBy(p => p.Name).Select(PromotionDto.FromEntity)];
    }

    public async Task<PromotionDto> Handle(GetPromotionByIdQuery request, CancellationToken ct)
    {
        var promo = await promotionRepository.FindAsync(request.Id, ct)
            ?? throw new NotFoundException(nameof(Promotion), request.Id);
        return PromotionDto.FromEntity(promo);
    }
}
