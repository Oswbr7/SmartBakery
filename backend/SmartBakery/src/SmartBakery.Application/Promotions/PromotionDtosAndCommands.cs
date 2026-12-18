using FluentValidation;
using MediatR;
using SmartBakery.Application.Common.Exceptions;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Domain.Entities;

namespace SmartBakery.Application.Promotions;

public sealed record PromotionDto(
    Guid Id,
    string Name,
    string? Description,
    decimal DiscountPercentage,
    DateOnly StartDate,
    DateOnly EndDate,
    bool IsActive)
{
    public static PromotionDto FromEntity(Promotion p) =>
        new(p.Id, p.Name, p.Description, p.DiscountPercentage, p.StartDate, p.EndDate, p.IsActive);
}

public sealed record CreatePromotionCommand(
    string Name,
    string? Description,
    decimal DiscountPercentage,
    DateOnly StartDate,
    DateOnly EndDate)
    : IRequest<PromotionDto>;

public sealed record UpdatePromotionCommand(
    Guid Id,
    string Name,
    string? Description,
    decimal DiscountPercentage,
    DateOnly StartDate,
    DateOnly EndDate)
    : IRequest<PromotionDto>;

public sealed record SetPromotionStatusCommand(Guid Id, bool IsActive) : IRequest<PromotionDto>;

public sealed class CreatePromotionCommandValidator : AbstractValidator<CreatePromotionCommand>
{
    public CreatePromotionCommandValidator()
    {
        RuleFor(c => c.Name).NotEmpty().MaximumLength(Promotion.NameMaxLength);
        RuleFor(c => c.DiscountPercentage).GreaterThan(0).LessThanOrEqualTo(100);
        RuleFor(c => c.EndDate).GreaterThanOrEqualTo(c => c.StartDate);
    }
}

public sealed class UpdatePromotionCommandValidator : AbstractValidator<UpdatePromotionCommand>
{
    public UpdatePromotionCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();
        RuleFor(c => c.Name).NotEmpty().MaximumLength(Promotion.NameMaxLength);
        RuleFor(c => c.DiscountPercentage).GreaterThan(0).LessThanOrEqualTo(100);
        RuleFor(c => c.EndDate).GreaterThanOrEqualTo(c => c.StartDate);
    }
}

public sealed class PromotionCommandHandler(
    IRepository<Promotion> promotionRepository)
    :
    IRequestHandler<CreatePromotionCommand, PromotionDto>,
    IRequestHandler<UpdatePromotionCommand, PromotionDto>,
    IRequestHandler<SetPromotionStatusCommand, PromotionDto>
{
    public async Task<PromotionDto> Handle(CreatePromotionCommand request, CancellationToken ct)
    {
        var promo = Promotion.Create(request.Name, request.Description, request.DiscountPercentage, request.StartDate, request.EndDate);
        promotionRepository.Add(promo);
        await promotionRepository.SaveChangesAsync(ct);
        return PromotionDto.FromEntity(promo);
    }

    public async Task<PromotionDto> Handle(UpdatePromotionCommand request, CancellationToken ct)
    {
        var promo = await promotionRepository.FindAsync(request.Id, ct)
            ?? throw new NotFoundException(nameof(Promotion), request.Id);
        promo.Update(request.Name, request.Description, request.DiscountPercentage, request.StartDate, request.EndDate);
        promotionRepository.Update(promo);
        await promotionRepository.SaveChangesAsync(ct);
        return PromotionDto.FromEntity(promo);
    }

    public async Task<PromotionDto> Handle(SetPromotionStatusCommand request, CancellationToken ct)
    {
        var promo = await promotionRepository.FindAsync(request.Id, ct)
            ?? throw new NotFoundException(nameof(Promotion), request.Id);
        if (request.IsActive) promo.Activate(); else promo.Deactivate();
        promotionRepository.Update(promo);
        await promotionRepository.SaveChangesAsync(ct);
        return PromotionDto.FromEntity(promo);
    }
}
