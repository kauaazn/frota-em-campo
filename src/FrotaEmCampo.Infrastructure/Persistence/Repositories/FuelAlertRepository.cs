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

    public Task<bool> ExistsForCurrentReadingAsync(Guid currentReadingId, CancellationToken cancellationToken = default) =>
        _dbContext.FuelAlerts
            .AsNoTracking()
            .AnyAsync(a => a.CurrentReadingId == currentReadingId, cancellationToken);

    public async Task<IReadOnlyList<FuelAlert>> GetAsync(
        Guid? machineId,
        DateTime? fromUtc,
        DateTime? toUtc,
        CancellationToken cancellationToken = default)
    {
        return await BuildQuery(machineId, fromUtc, toUtc)
            .OrderByDescending(a => a.CurrentCollectedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<PagedResult<FuelAlert>> GetPagedAsync(
        Guid? machineId,
        DateTime? fromUtc,
        DateTime? toUtc,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = BuildQuery(machineId, fromUtc, toUtc);
        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(a => a.CurrentCollectedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<FuelAlert>(items, totalCount, page, pageSize);
    }

    private IQueryable<FuelAlert> BuildQuery(Guid? machineId, DateTime? fromUtc, DateTime? toUtc)
    {
        var query = _dbContext.FuelAlerts.AsNoTracking();

        if (machineId is not null)
            query = query.Where(a => a.MachineId == machineId.Value);

        if (fromUtc is not null)
            query = query.Where(a => a.CurrentCollectedAtUtc >= fromUtc.Value);

        if (toUtc is not null)
            query = query.Where(a => a.CurrentCollectedAtUtc <= toUtc.Value);

        return query;
    }
}
