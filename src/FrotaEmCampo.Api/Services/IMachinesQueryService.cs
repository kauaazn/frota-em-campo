using FrotaEmCampo.Api.Dtos;

namespace FrotaEmCampo.Api.Services;

public interface IMachinesQueryService
{
    Task<IReadOnlyList<MachineDto>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<MachineDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
}
