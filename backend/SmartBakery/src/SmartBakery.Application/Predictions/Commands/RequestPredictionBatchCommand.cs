using FluentValidation;
using MediatR;

namespace SmartBakery.Application.Predictions.Commands;

public sealed record PredictionItemDto(Guid ProductId, decimal PredictedQuantity, string ModelVersion);

public sealed record BatchPredictionsDto(DateOnly Date, IReadOnlyList<PredictionItemDto> Predictions);

public sealed record RequestPredictionBatchCommand(DateOnly Date, IReadOnlyList<Guid> ProductIds)
    : IRequest<BatchPredictionsDto>;

public sealed class RequestPredictionBatchCommandValidator : AbstractValidator<RequestPredictionBatchCommand>
{
    public RequestPredictionBatchCommandValidator()
    {
        RuleFor(c => c.Date).NotEmpty();
        RuleFor(c => c.ProductIds).NotEmpty();
    }
}

/// <summary>Genera predicciones para varios productos reutilizando el caso de uso individual.</summary>
public sealed class RequestPredictionBatchCommandHandler(ISender sender)
    : IRequestHandler<RequestPredictionBatchCommand, BatchPredictionsDto>
{
    public async Task<BatchPredictionsDto> Handle(RequestPredictionBatchCommand request, CancellationToken cancellationToken)
    {
        var items = new List<PredictionItemDto>();
        foreach (var productId in request.ProductIds.Distinct())
        {
            var prediction = await sender.Send(new RequestPredictionCommand(productId, request.Date), cancellationToken);
            items.Add(new PredictionItemDto(prediction.ProductId, prediction.PredictedQuantity, prediction.ModelVersion));
        }

        return new BatchPredictionsDto(request.Date, items);
    }
}
