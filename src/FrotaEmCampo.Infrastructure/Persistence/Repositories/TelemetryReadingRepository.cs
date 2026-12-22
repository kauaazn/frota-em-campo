using FrotaEmCampo.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace FrotaEmCampo.Infrastructure.Persistence.Repositories;

public class TelemetryReadingRepository : ITelemetryReadingRepository
{
    private readonly FrotaDbContext _dbContext;
    private readonly ILogger<TelemetryReadingRepository> _logger;

    public TelemetryReadingRepository(FrotaDbContext dbContext, ILogger<TelemetryReadingRepository> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<bool> TryInsertAsync(TelemetryReading reading, CancellationToken cancellationToken = default)
    {
        // A batch is processed through a single DbContext, so a reading repeated within the
        // same batch is caught here, in memory, before it ever reaches the database.
        if (_dbContext.Readings.Local.Any(r => r.Id == reading.Id))
        {
            LogDuplicate(reading);
            return false;
        }

        _dbContext.Readings.Add(reading);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            _dbContext.Entry(reading).State = EntityState.Detached;
            LogDuplicate(reading);
            return false;
        }
    }

    private void LogDuplicate(TelemetryReading reading) =>
        _logger.LogInformation(
            "Duplicate reading {ReadingId} for machine {MachineId} ignored",
            reading.Id,
            reading.MachineId);

    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

    public Task<TelemetryReading?> GetLatestBeforeAsync(Guid machineId, DateTime beforeUtc, CancellationToken cancellationToken = default) =>
        _dbContext.Readings
            .AsNoTracking()
            .Where(r => r.MachineId == machineId && r.CollectedAtUtc < beforeUtc)
            .OrderByDescending(r => r.CollectedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<TelemetryReading>> GetWindowBeforeAsync(
        Guid machineId,
        DateTime fromUtc,
        DateTime beforeUtc,
        CancellationToken cancellationToken = default) =>
        await _dbContext.Readings
            .AsNoTracking()
            .Where(r => r.MachineId == machineId && r.CollectedAtUtc >= fromUtc && r.CollectedAtUtc < beforeUtc)
            .OrderBy(r => r.CollectedAtUtc)
            .ToListAsync(cancellationToken);

    public Task<TelemetryReading?> GetLatestAsync(Guid machineId, CancellationToken cancellationToken = default) =>
        _dbContext.Readings
            .AsNoTracking()
            .Where(r => r.MachineId == machineId)
            .OrderByDescending(r => r.CollectedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, TelemetryReading>> GetLatestByMachinesAsync(
        IEnumerable<Guid> machineIds,
        CancellationToken cancellationToken = default)
    {
        var ids = machineIds.Distinct().ToList();
        if (ids.Count == 0)
            return new Dictionary<Guid, TelemetryReading>();

        var result = new Dictionary<Guid, TelemetryReading>();
        foreach (var id in ids)
        {
            var latest = await GetLatestAsync(id, cancellationToken);
            if (latest is not null)
                result[id] = latest;
        }

        return result;
    }

    public async Task<PagedResult<TelemetryReading>> GetByMachineAndRangeAsync(
        Guid machineId,
        DateTime? fromUtc,
        DateTime? toUtc,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Readings.AsNoTracking().Where(r => r.MachineId == machineId);

        if (fromUtc is not null)
            query = query.Where(r => r.CollectedAtUtc >= fromUtc.Value);

        if (toUtc is not null)
            query = query.Where(r => r.CollectedAtUtc <= toUtc.Value);

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderBy(r => r.CollectedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<TelemetryReading>(items, totalCount, page, pageSize);
    }

    public async Task<IReadOnlyList<TelemetryReading>> GetByMachineAndDayAsync(Guid machineId, DateOnly date, CancellationToken cancellationToken = default)
    {
        var dayStart = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var dayEnd = dayStart.AddDays(1);

        return await _dbContext.Readings
            .AsNoTracking()
            .Where(r => r.MachineId == machineId && r.CollectedAtUtc >= dayStart && r.CollectedAtUtc < dayEnd)
            .OrderBy(r => r.CollectedAtUtc)
            .ToListAsync(cancellationToken);
    }
}
