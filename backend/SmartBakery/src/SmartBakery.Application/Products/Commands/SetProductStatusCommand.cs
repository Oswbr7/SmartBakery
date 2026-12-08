using MediatR;
using SmartBakery.Application.Common.Exceptions;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Domain.Entities;

namespace SmartBakery.Application.Products.Commands;

/// <summary>
/// Activa o desactiva un producto (PATCH /api/v1/products/{id}/status).
/// Un producto con ventas históricas nunca se elimina: se desactiva.
/// </summary>
public sealed record SetProductStatusCommand(Guid Id, bool IsActive) : IRequest<ProductDto>;

public sealed class SetProductStatusCommandHandler(IRepository<Product> productRepository)
    : IRequestHandler<SetProductStatusCommand, ProductDto>
{
    public async Task<ProductDto> Handle(SetProductStatusCommand request, CancellationToken cancellationToken)
    {
        var product = await productRepository.FindAsync(request.Id, cancellationToken, p => p.Category!)
            ?? throw new NotFoundException(nameof(Product), request.Id);

        if (request.IsActive)
            product.Activate();
        else
            product.Deactivate();

        productRepository.Update(product);
        await productRepository.SaveChangesAsync(cancellationToken);

        return ProductDto.FromEntity(product);
    }
}
