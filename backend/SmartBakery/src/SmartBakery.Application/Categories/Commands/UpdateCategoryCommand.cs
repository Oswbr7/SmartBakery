using FluentValidation;
using MediatR;
using SmartBakery.Application.Common.Exceptions;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Domain.Entities;

namespace SmartBakery.Application.Categories.Commands;

public sealed record UpdateCategoryCommand(Guid Id, string Name, string? Description) : IRequest<CategoryDto>;

public sealed class UpdateCategoryCommandValidator : AbstractValidator<UpdateCategoryCommand>
{
    public UpdateCategoryCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();
        RuleFor(c => c.Name).NotEmpty().MaximumLength(Category.NameMaxLength);
    }
}

public sealed class UpdateCategoryCommandHandler(IRepository<Category> categoryRepository)
    : IRequestHandler<UpdateCategoryCommand, CategoryDto>
{
    public async Task<CategoryDto> Handle(UpdateCategoryCommand request, CancellationToken cancellationToken)
    {
        var category = await categoryRepository.FindAsync(request.Id, cancellationToken)
            ?? throw new NotFoundException(nameof(Category), request.Id);

        if (await categoryRepository.AnyAsync(c => c.Name == request.Name && c.Id != request.Id, cancellationToken))
            throw new ConflictException($"Category '{request.Name}' already exists.");

        category.Update(request.Name, request.Description);

        categoryRepository.Update(category);
        await categoryRepository.SaveChangesAsync(cancellationToken);

        return CategoryDto.FromEntity(category);
    }
}
