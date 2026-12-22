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

    public Task<bool> ExistsForCurrentReadingAsync(Guid currentReadingId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Alerts.Any(a => a.CurrentReadingId == currentReadingId));

    public Task<IReadOnlyList<FuelAlert>> GetAsync(Guid? machineId, DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken = default)
    {
        var filtered = Filter(machineId, fromUtc, toUtc);
        return Task.FromResult<IReadOnlyList<FuelAlert>>(filtered);
    }

    public Task<PagedResult<FuelAlert>> GetPagedAsync(
        Guid? machineId,
        DateTime? fromUtc,
        DateTime? toUtc,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var filtered = Filter(machineId, fromUtc, toUtc);
        var items = filtered.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return Task.FromResult(new PagedResult<FuelAlert>(items, filtered.Count, page, pageSize));
    }

    private List<FuelAlert> Filter(Guid? machineId, DateTime? fromUtc, DateTime? toUtc)
    {
        IEnumerable<FuelAlert> query = Alerts;
        if (machineId is not null)
            query = query.Where(a => a.MachineId == machineId.Value);
        if (fromUtc is not null)
            query = query.Where(a => a.CurrentCollectedAtUtc >= fromUtc.Value);
        if (toUtc is not null)
            query = query.Where(a => a.CurrentCollectedAtUtc <= toUtc.Value);
        return query.OrderByDescending(a => a.CurrentCollectedAtUtc).ToList();
    }
}
