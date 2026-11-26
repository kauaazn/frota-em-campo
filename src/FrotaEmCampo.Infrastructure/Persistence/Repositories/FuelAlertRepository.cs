using FrotaEmCampo.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FrotaEmCampo.Infrastructure.Persistence.Repositories;

public class FuelAlertRepository : IFuelAlertRepository
{
    private readonly FrotaDbContext _dbContext;

    public FuelAlertRepository(FrotaDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task AddAsync(FuelAlert alert, CancellationToken cancellationToken = default)
    {
        _dbContext.FuelAlerts.Add(alert);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<FuelAlert>> GetAsync(
        Guid? machineId,
        DateTime? fromUtc,
        DateTime? toUtc,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.FuelAlerts.AsNoTracking();

        if (machineId is not null)
            query = query.Where(a => a.MachineId == machineId.Value);

        if (fromUtc is not null)
            query = query.Where(a => a.CurrentCollectedAtUtc >= fromUtc.Value);

        if (toUtc is not null)
            query = query.Where(a => a.CurrentCollectedAtUtc <= toUtc.Value);

        return await query
            .OrderByDescending(a => a.CurrentCollectedAtUtc)
            .ToListAsync(cancellationToken);
    }
}
