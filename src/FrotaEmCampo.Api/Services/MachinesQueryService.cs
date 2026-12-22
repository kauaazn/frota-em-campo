using FrotaEmCampo.Api.Dtos;
using FrotaEmCampo.Domain.Entities;
using FrotaEmCampo.Domain.Rules;
using FrotaEmCampo.Infrastructure.Caching;
using FrotaEmCampo.Infrastructure.Persistence.Repositories;
using Microsoft.Extensions.Logging;

namespace FrotaEmCampo.Api.Services;

public class MachinesQueryService : IMachinesQueryService
{
    private readonly IMachineRepository _machineRepository;
    private readonly ITelemetryReadingRepository _readingRepository;
    private readonly IMachineStateCache _machineStateCache;
    private readonly MachineStatusClassifier _statusClassifier;
    private readonly ILogger<MachinesQueryService> _logger;

    public MachinesQueryService(
        IMachineRepository machineRepository,
        ITelemetryReadingRepository readingRepository,
        IMachineStateCache machineStateCache,
        MachineStatusClassifier statusClassifier,
        ILogger<MachinesQueryService> logger)
    {
        _machineRepository = machineRepository;
        _readingRepository = readingRepository;
        _machineStateCache = machineStateCache;
        _statusClassifier = statusClassifier;
        _logger = logger;
    }

    public async Task<IReadOnlyList<MachineDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var machines = await _machineRepository.GetAllAsync(cancellationToken);
        var states = new Dictionary<Guid, MachineLastState>();

        try
        {
            var cached = await _machineStateCache.GetAllAsync(machines.Select(m => m.Id), cancellationToken);
            foreach (var kv in cached)
                states[kv.Key] = kv.Value;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Redis unavailable while loading fleet states; falling back to PostgreSQL");
        }

        // Cache-aside fallback: fill any missing machine states from PostgreSQL and repopulate Redis.
        var missingIds = machines.Select(m => m.Id).Where(id => !states.ContainsKey(id)).ToList();
        if (missingIds.Count > 0)
        {
            var latestReadings = await _readingRepository.GetLatestByMachinesAsync(missingIds, cancellationToken);
            foreach (var (machineId, reading) in latestReadings)
            {
                var state = MachineLastState.FromReading(reading, _statusClassifier.Classify(reading.Rpm));
                states[machineId] = state;
                await TryRepopulateCacheAsync(state, cancellationToken);
            }
        }

        return machines.Select(m => ToDto(m, states.GetValueOrDefault(m.Id))).ToList();
    }

    public async Task<MachineDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var machine = await _machineRepository.GetByIdAsync(id, cancellationToken);
        if (machine is null)
            return null;

        MachineLastState? state = null;
        try
        {
            state = await _machineStateCache.GetAsync(id, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Redis unavailable while loading state for machine {MachineId}; falling back to PostgreSQL", id);
        }

        if (state is null)
        {
            var latest = await _readingRepository.GetLatestAsync(id, cancellationToken);
            if (latest is not null)
            {
                state = MachineLastState.FromReading(latest, _statusClassifier.Classify(latest.Rpm));
                await TryRepopulateCacheAsync(state, cancellationToken);
            }
        }

        return ToDto(machine, state);
    }

    private async Task TryRepopulateCacheAsync(MachineLastState state, CancellationToken cancellationToken)
    {
        try
        {
            await _machineStateCache.SetIfNewerAsync(state, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Could not repopulate Redis state for machine {MachineId}", state.MachineId);
        }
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
