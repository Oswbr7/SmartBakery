using FluentValidation;
using MediatR;
using SmartBakery.Application.Common.Exceptions;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Domain.Entities;

namespace SmartBakery.Application.Products.Commands;

/// <summary>Registra unidades de producción terminada para un producto (solo Admin).</summary>
public sealed record ReceiveProductStockCommand(Guid ProductId, int Quantity) : IRequest<ProductDto>;

public sealed class ReceiveProductStockCommandValidator : AbstractValidator<ReceiveProductStockCommand>
{
    public ReceiveProductStockCommandValidator()
    {
        RuleFor(c => c.ProductId).NotEmpty();
        RuleFor(c => c.Quantity).GreaterThan(0);
    }
}

public sealed class ReceiveProductStockCommandHandler(IRepository<Product> productRepository)
    : IRequestHandler<ReceiveProductStockCommand, ProductDto>
{
    public async Task<ProductDto> Handle(ReceiveProductStockCommand request, CancellationToken cancellationToken)
    {
        var product = await productRepository.FindAsync(request.ProductId, cancellationToken, p => p.Category!)
            ?? throw new NotFoundException(nameof(Product), request.ProductId);

        product.ReceiveStock(request.Quantity);
        productRepository.Update(product);
        await productRepository.SaveChangesAsync(cancellationToken);

        return ProductDto.FromEntity(product);
    }
}
