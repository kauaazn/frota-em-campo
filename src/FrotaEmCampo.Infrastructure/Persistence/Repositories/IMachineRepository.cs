using FrotaEmCampo.Domain.Entities;

namespace FrotaEmCampo.Infrastructure.Persistence.Repositories;

public interface IMachineRepository
{
    Task<IReadOnlyList<Machine>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<Machine?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
}
