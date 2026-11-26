using FrotaEmCampo.Api.Dtos;

namespace FrotaEmCampo.Api.Services;

public interface IAlertsQueryService
{
    Task<IReadOnlyList<AlertDto>> GetAsync(
        Guid? machineId,
        DateTime? fromUtc,
        DateTime? toUtc,
        CancellationToken cancellationToken = default);
}
