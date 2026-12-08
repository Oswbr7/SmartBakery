using FluentValidation;
using MediatR;
using SmartBakery.Application.Common.Exceptions;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Domain.Entities;

namespace SmartBakery.Application.Categories.Commands;

public sealed record CreateCategoryCommand(string Name, string? Description) : IRequest<CategoryDto>;

public sealed class CreateCategoryCommandValidator : AbstractValidator<CreateCategoryCommand>
{
    public CreateCategoryCommandValidator()
    {
        RuleFor(c => c.Name).NotEmpty().MaximumLength(Category.NameMaxLength);
    }
}

public sealed class CreateCategoryCommandHandler(IRepository<Category> categoryRepository)
    : IRequestHandler<CreateCategoryCommand, CategoryDto>
{
    public async Task<CategoryDto> Handle(CreateCategoryCommand request, CancellationToken cancellationToken)
    {
        // El nombre tiene índice único en la base de datos; validarlo aquí
        // convierte el error de constraint en un 409 entendible.
        if (await categoryRepository.AnyAsync(c => c.Name == request.Name, cancellationToken))
            throw new ConflictException($"Category '{request.Name}' already exists.");

        var category = Category.Create(request.Name, request.Description);

        categoryRepository.Add(category);
        await categoryRepository.SaveChangesAsync(cancellationToken);

        return CategoryDto.FromEntity(category);
    }
}
