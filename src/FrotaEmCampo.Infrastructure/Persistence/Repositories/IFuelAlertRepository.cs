using FrotaEmCampo.Domain.Entities;

namespace FrotaEmCampo.Infrastructure.Persistence.Repositories;

public interface IFuelAlertRepository
{
    Task AddAsync(FuelAlert alert, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<FuelAlert>> GetAsync(
        Guid? machineId,
        DateTime? fromUtc,
        DateTime? toUtc,
        CancellationToken cancellationToken = default);
}
