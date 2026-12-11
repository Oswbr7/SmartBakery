using MediatR;
using SmartBakery.Application.Common.Exceptions;
using SmartBakery.Application.Common.Interfaces;
using SmartBakery.Domain.Common;
using SmartBakery.Domain.Entities;
using SmartBakery.Domain.Enums;

namespace SmartBakery.Application.Models.Commands;

/// <summary>Rechaza un candidato: se marca Rejected y se retira de candidates/ en Python.</summary>
public sealed record RejectModelCommand(Guid Id) : IRequest<ModelVersionDto>;

public sealed class RejectModelCommandHandler(
    IRepository<ModelVersion> modelRepository,
    IMachineLearningClient mlClient)
    : IRequestHandler<RejectModelCommand, ModelVersionDto>
{
    public async Task<ModelVersionDto> Handle(RejectModelCommand request, CancellationToken cancellationToken)
    {
        var candidate = await modelRepository.FindAsync(request.Id, cancellationToken)
            ?? throw new NotFoundException(nameof(ModelVersion), request.Id);

        if (candidate.Status == ModelStatus.Rejected)
            return ModelVersionDto.FromEntity(candidate);

        if (candidate.Status != ModelStatus.Candidate)
            throw new DomainException($"Only a Candidate can be rejected (current status: {candidate.Status}).");

        await mlClient.RejectModelAsync(candidate.Version, cancellationToken);

        candidate.Reject();
        modelRepository.Update(candidate);
        await modelRepository.SaveChangesAsync(cancellationToken);

        return ModelVersionDto.FromEntity(candidate);
    }
}
