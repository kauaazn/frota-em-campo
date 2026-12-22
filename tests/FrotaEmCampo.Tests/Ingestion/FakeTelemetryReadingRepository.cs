using FrotaEmCampo.Domain.Entities;
using FrotaEmCampo.Infrastructure.Persistence.Repositories;

namespace FrotaEmCampo.Tests.Ingestion;

public class FakeTelemetryReadingRepository : ITelemetryReadingRepository
{
    private readonly Dictionary<Guid, TelemetryReading> _byId = new();

    public Task<bool> TryInsertAsync(TelemetryReading reading, CancellationToken cancellationToken = default)
    {
        if (!_byId.TryAdd(reading.Id, reading))
            return Task.FromResult(false);

        return Task.FromResult(true);
    }

    public Task<TelemetryReading?> GetLatestBeforeAsync(Guid machineId, DateTime beforeUtc, CancellationToken cancellationToken = default)
    {
        var latest = _byId.Values
            .Where(r => r.MachineId == machineId && r.CollectedAtUtc < beforeUtc)
            .OrderByDescending(r => r.CollectedAtUtc)
            .FirstOrDefault();

        return Task.FromResult(latest);
    }

    public Task<IReadOnlyList<TelemetryReading>> GetWindowBeforeAsync(
        Guid machineId,
        DateTime fromUtc,
        DateTime beforeUtc,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<TelemetryReading> window = _byId.Values
            .Where(r => r.MachineId == machineId && r.CollectedAtUtc >= fromUtc && r.CollectedAtUtc < beforeUtc)
            .OrderBy(r => r.CollectedAtUtc)
            .ToList();

        return Task.FromResult(window);
    }

    public Task<TelemetryReading?> GetLatestAsync(Guid machineId, CancellationToken cancellationToken = default)
    {
        var latest = _byId.Values
            .Where(r => r.MachineId == machineId)
            .OrderByDescending(r => r.CollectedAtUtc)
            .FirstOrDefault();

        return Task.FromResult(latest);
    }

    public Task<IReadOnlyDictionary<Guid, TelemetryReading>> GetLatestByMachinesAsync(
        IEnumerable<Guid> machineIds,
        CancellationToken cancellationToken = default)
    {
        var ids = machineIds.ToHashSet();
        IReadOnlyDictionary<Guid, TelemetryReading> latest = _byId.Values
            .Where(r => ids.Contains(r.MachineId))
            .GroupBy(r => r.MachineId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(r => r.CollectedAtUtc).First());

        return Task.FromResult(latest);
    }

    public Task<PagedResult<TelemetryReading>> GetByMachineAndRangeAsync(
        Guid machineId, DateTime? fromUtc, DateTime? toUtc, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = _byId.Values.Where(r => r.MachineId == machineId);
        if (fromUtc is not null)
            query = query.Where(r => r.CollectedAtUtc >= fromUtc.Value);
        if (toUtc is not null)
            query = query.Where(r => r.CollectedAtUtc <= toUtc.Value);

        var ordered = query.OrderBy(r => r.CollectedAtUtc).ToList();
        var items = ordered.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return Task.FromResult(new PagedResult<TelemetryReading>(items, ordered.Count, page, pageSize));
    }

    public Task<IReadOnlyList<TelemetryReading>> GetByMachineAndDayAsync(Guid machineId, DateOnly date, CancellationToken cancellationToken = default)
    {
        var dayStart = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var dayEnd = dayStart.AddDays(1);
        IReadOnlyList<TelemetryReading> list = _byId.Values
            .Where(r => r.MachineId == machineId && r.CollectedAtUtc >= dayStart && r.CollectedAtUtc < dayEnd)
            .OrderBy(r => r.CollectedAtUtc)
            .ToList();
        return Task.FromResult(list);
    }
}
