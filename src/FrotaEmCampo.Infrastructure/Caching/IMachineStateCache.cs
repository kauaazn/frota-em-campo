using FrotaEmCampo.Domain.Entities;

namespace FrotaEmCampo.Infrastructure.Caching;

public interface IMachineStateCache
{
    Task<MachineLastState?> GetAsync(Guid machineId, CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, MachineLastState>> GetAllAsync(
        IEnumerable<Guid> machineIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Stores <paramref name="state"/> only if it is newer than whatever is currently cached for
    /// that machine. Returns true if the cache was updated, false if a newer state already won.
    /// The check-and-set happens atomically in Redis so concurrent consumers can't race each other.
    /// </summary>
    Task<bool> SetIfNewerAsync(MachineLastState state, CancellationToken cancellationToken = default);
}
