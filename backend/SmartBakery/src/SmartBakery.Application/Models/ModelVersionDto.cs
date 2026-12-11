using SmartBakery.Domain.Entities;
using SmartBakery.Domain.Enums;

namespace SmartBakery.Application.Models;

public sealed record ModelVersionDto(
    Guid Id,
    string Version,
    string Algorithm,
    ModelStatus Status,
    double? Mae,
    double? Rmse,
    double? R2,
    DateTime TrainingDate)
{
    public static ModelVersionDto FromEntity(ModelVersion model) =>
        new(model.Id, model.Version, model.Algorithm, model.Status, model.Mae, model.Rmse, model.R2, model.TrainingDate);
}
