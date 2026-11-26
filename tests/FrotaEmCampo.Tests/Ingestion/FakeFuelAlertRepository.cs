using FrotaEmCampo.Domain.Entities;
using FrotaEmCampo.Infrastructure.Persistence.Repositories;

namespace FrotaEmCampo.Tests.Ingestion;

public class FakeFuelAlertRepository : IFuelAlertRepository
{
    public List<FuelAlert> Alerts { get; } = new();

    public Task AddAsync(FuelAlert alert, CancellationToken cancellationToken = default)
    {
        Alerts.Add(alert);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<FuelAlert>> GetAsync(Guid? machineId, DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<FuelAlert>>(Alerts);
}
