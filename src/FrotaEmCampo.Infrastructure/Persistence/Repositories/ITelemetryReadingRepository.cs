using FrotaEmCampo.Domain.Entities;

namespace FrotaEmCampo.Infrastructure.Persistence.Repositories;

public interface ITelemetryReadingRepository
{
    /// <summary>
    /// Attempts to insert a reading. Returns false, without throwing, when a reading with the
    /// same id already exists (the unique-violation path is caught internally) — this is the
    /// pipeline's idempotency check, with no prior SELECT.
    /// </summary>
    Task<bool> TryInsertAsync(TelemetryReading reading, CancellationToken cancellationToken = default);

    /// <summary>Most recent reading for the machine collected strictly before <paramref name="beforeUtc"/>, if any.</summary>
    Task<TelemetryReading?> GetLatestBeforeAsync(Guid machineId, DateTime beforeUtc, CancellationToken cancellationToken = default);

    Task<PagedResult<TelemetryReading>> GetByMachineAndRangeAsync(
        Guid machineId,
        DateTime? fromUtc,
        DateTime? toUtc,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TelemetryReading>> GetByMachineAndDayAsync(
        Guid machineId,
        DateOnly date,
        CancellationToken cancellationToken = default);
}
