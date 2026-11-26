using FrotaEmCampo.Api.Dtos;

namespace FrotaEmCampo.Api.Services;

public interface IReadingsQueryService
{
    /// <summary>Returns null when the machine does not exist.</summary>
    Task<PagedResponseDto<ReadingDto>?> GetPagedAsync(
        Guid machineId,
        DateTime? fromUtc,
        DateTime? toUtc,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}
