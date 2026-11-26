using FrotaEmCampo.Api.Dtos;

namespace FrotaEmCampo.Api.Services;

public interface IUtilizationQueryService
{
    /// <summary>Returns null when the machine does not exist.</summary>
    Task<UtilizationDto?> GetAsync(Guid machineId, DateOnly date, CancellationToken cancellationToken = default);
}
