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

    public Task<PagedResult<TelemetryReading>> GetByMachineAndRangeAsync(
        Guid machineId, DateTime? fromUtc, DateTime? toUtc, int page, int pageSize, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("Not needed by these tests.");

    public Task<IReadOnlyList<TelemetryReading>> GetByMachineAndDayAsync(Guid machineId, DateOnly date, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("Not needed by these tests.");
}
