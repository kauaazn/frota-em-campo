using FrotaEmCampo.Api.Dtos;
using FrotaEmCampo.Domain.Entities;
using FrotaEmCampo.Infrastructure.Caching;
using FrotaEmCampo.Infrastructure.Persistence.Repositories;

namespace FrotaEmCampo.Api.Services;

public class MachinesQueryService : IMachinesQueryService
{
    private readonly IMachineRepository _machineRepository;
    private readonly IMachineStateCache _machineStateCache;

    public MachinesQueryService(IMachineRepository machineRepository, IMachineStateCache machineStateCache)
    {
        _machineRepository = machineRepository;
        _machineStateCache = machineStateCache;
    }

    public async Task<IReadOnlyList<MachineDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var machines = await _machineRepository.GetAllAsync(cancellationToken);
        var states = await _machineStateCache.GetAllAsync(machines.Select(m => m.Id), cancellationToken);

        return machines.Select(m => ToDto(m, states.GetValueOrDefault(m.Id))).ToList();
    }

    public async Task<MachineDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var machine = await _machineRepository.GetByIdAsync(id, cancellationToken);
        if (machine is null)
            return null;

        var state = await _machineStateCache.GetAsync(id, cancellationToken);
        return ToDto(machine, state);
    }

    private static MachineDto ToDto(Machine machine, MachineLastState? state) => new(
        machine.Id,
        machine.Name,
        machine.Type,
        state is null
            ? null
            : new MachineLastStateDto(
                state.CollectedAtUtc,
                state.Latitude,
                state.Longitude,
                state.HourMeter,
                state.Rpm,
                state.FuelLevelPercent,
                state.Status));
}
