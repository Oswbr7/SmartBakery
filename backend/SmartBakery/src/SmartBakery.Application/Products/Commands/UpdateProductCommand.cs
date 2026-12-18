using FluentValidation;
using MediatR;
using SmartBakery.Application.Common.Exceptions;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Domain.Entities;

namespace SmartBakery.Application.Products.Commands;

public sealed record UpdateProductCommand(Guid Id, Guid CategoryId, string Name, string? Description, decimal Price)
    : IRequest<ProductDto>;

public sealed class UpdateProductCommandValidator : AbstractValidator<UpdateProductCommand>
{
    public UpdateProductCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();
        RuleFor(c => c.CategoryId).NotEmpty();
        RuleFor(c => c.Name).NotEmpty().MaximumLength(Product.NameMaxLength);
        RuleFor(c => c.Price).GreaterThan(0);
    }
}

public sealed class UpdateProductCommandHandler(
    IRepository<Product> productRepository,
    IRepository<Category> categoryRepository,
    IRepository<ProductPriceHistory> priceHistoryRepository)
    : IRequestHandler<UpdateProductCommand, ProductDto>
{
    public async Task<ProductDto> Handle(UpdateProductCommand request, CancellationToken cancellationToken)
    {
        var product = await productRepository.FindAsync(request.Id, cancellationToken)
            ?? throw new NotFoundException(nameof(Product), request.Id);

        var category = await categoryRepository.FindAsync(request.CategoryId, cancellationToken)
            ?? throw new NotFoundException(nameof(Category), request.CategoryId);

        if (product.Price != request.Price)
        {
            priceHistoryRepository.Add(ProductPriceHistory.Record(
                product.Id, product.Price, request.Price, DateTime.UtcNow));
        }

        product.Update(category.Id, request.Name, request.Description);
        product.ChangePrice(request.Price);

        productRepository.Update(product);
        await productRepository.SaveChangesAsync(cancellationToken);

        return ProductDto.FromEntity(product) with { CategoryName = category.Name };
    }
}
