using FrotaEmCampo.Api.Dtos;

namespace FrotaEmCampo.Api.Services;

public interface IAlertsQueryService
{
    Task<PagedResponseDto<AlertDto>> GetPagedAsync(
        Guid? machineId,
        DateTime? fromUtc,
        DateTime? toUtc,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}
