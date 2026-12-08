using FluentValidation;
using MediatR;
using SmartBakery.Application.Common.Exceptions;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Domain.Entities;

namespace SmartBakery.Application.Products.Commands;

public sealed record CreateProductCommand(Guid CategoryId, string Name, string? Description, decimal Price)
    : IRequest<ProductDto>;

public sealed class CreateProductCommandValidator : AbstractValidator<CreateProductCommand>
{
    public CreateProductCommandValidator()
    {
        RuleFor(c => c.CategoryId).NotEmpty();
        RuleFor(c => c.Name).NotEmpty().MaximumLength(Product.NameMaxLength);
        RuleFor(c => c.Price).GreaterThan(0);
    }
}

public sealed class CreateProductCommandHandler(
    IRepository<Product> productRepository,
    IRepository<Category> categoryRepository)
    : IRequestHandler<CreateProductCommand, ProductDto>
{
    public async Task<ProductDto> Handle(CreateProductCommand request, CancellationToken cancellationToken)
    {
        // La categoría debe existir: una FK inválida es un error del cliente
        // (404), no un error de base de datos (500).
        var category = await categoryRepository.FindAsync(request.CategoryId, cancellationToken)
            ?? throw new NotFoundException(nameof(Category), request.CategoryId);

        var product = Product.Create(category.Id, request.Name, request.Description, request.Price);

        productRepository.Add(product);
        await productRepository.SaveChangesAsync(cancellationToken);

        // El DTO necesita CategoryName y la navegación no está cargada:
        // la tomamos de la categoría que ya tenemos en memoria.
        return ProductDto.FromEntity(product) with { CategoryName = category.Name };
    }
}
