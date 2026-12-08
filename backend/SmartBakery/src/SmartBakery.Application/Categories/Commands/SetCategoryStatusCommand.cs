using MediatR;
using SmartBakery.Application.Common.Exceptions;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Domain.Entities;

namespace SmartBakery.Application.Categories.Commands;

/// <summary>Activa o desactiva una categoría (PATCH /api/v1/categories/{id}/status).</summary>
public sealed record SetCategoryStatusCommand(Guid Id, bool IsActive) : IRequest<CategoryDto>;

public sealed class SetCategoryStatusCommandHandler(IRepository<Category> categoryRepository)
    : IRequestHandler<SetCategoryStatusCommand, CategoryDto>
{
    public async Task<CategoryDto> Handle(SetCategoryStatusCommand request, CancellationToken cancellationToken)
    {
        var category = await categoryRepository.FindAsync(request.Id, cancellationToken)
            ?? throw new NotFoundException(nameof(Category), request.Id);

        if (request.IsActive)
            category.Activate();
        else
            category.Deactivate();

        categoryRepository.Update(category);
        await categoryRepository.SaveChangesAsync(cancellationToken);

        return CategoryDto.FromEntity(category);
    }
}
