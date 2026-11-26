using FrotaEmCampo.Domain.Entities;
using FrotaEmCampo.Domain.Rules;
using FrotaEmCampo.Infrastructure.Caching;

namespace FrotaEmCampo.Tests.Ingestion;

public class FakeMachineStateCache : IMachineStateCache
{
    private readonly Dictionary<Guid, MachineLastState> _states = new();

    public Task<MachineLastState?> GetAsync(Guid machineId, CancellationToken cancellationToken = default) =>
        Task.FromResult(_states.GetValueOrDefault(machineId));

    public Task<IReadOnlyDictionary<Guid, MachineLastState>> GetAllAsync(IEnumerable<Guid> machineIds, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<Guid, MachineLastState>>(
            machineIds.Where(_states.ContainsKey).ToDictionary(id => id, id => _states[id]));

    public Task<bool> SetIfNewerAsync(MachineLastState state, CancellationToken cancellationToken = default)
    {
        var current = _states.GetValueOrDefault(state.MachineId);
        if (!MachineStateFreshnessRule.ShouldUpdate(current?.CollectedAtUtc, state.CollectedAtUtc))
            return Task.FromResult(false);

        _states[state.MachineId] = state;
        return Task.FromResult(true);
    }
}
