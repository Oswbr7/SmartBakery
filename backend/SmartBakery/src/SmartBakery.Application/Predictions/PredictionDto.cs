using SmartBakery.Domain.Entities;

namespace SmartBakery.Application.Predictions;

public sealed record PredictionDto(
    Guid Id,
    Guid ProductId,
    string ProductName,
    DateOnly PredictionDate,
    decimal PredictedQuantity,
    string ModelVersion,
    DateTime CreatedAt)
{
    public static PredictionDto FromEntity(Prediction prediction, string productName, string modelVersion) =>
        new(
            prediction.Id,
            prediction.ProductId,
            productName,
            prediction.PredictionDate,
            prediction.PredictedQuantity,
            modelVersion,
            prediction.CreatedAt);
}
