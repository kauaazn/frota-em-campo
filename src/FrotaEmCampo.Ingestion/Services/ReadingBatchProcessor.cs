using FrotaEmCampo.Domain.Entities;
using FrotaEmCampo.Domain.Rules;
using FrotaEmCampo.Infrastructure.Caching;
using FrotaEmCampo.Infrastructure.Messaging.Contracts;
using FrotaEmCampo.Infrastructure.Persistence.Repositories;
using Microsoft.Extensions.Logging;

namespace FrotaEmCampo.Ingestion.Services;

/// <summary>
/// Turns one batch of readings (possibly out of order, possibly containing duplicates) into
/// durable state: sorts by collection timestamp first, inserts each reading idempotently,
/// checks for fuel anomalies across the continuous stopped window, and refreshes the machine's
/// cached last-known state once with compare-and-set.
/// </summary>
public class ReadingBatchProcessor : IReadingBatchProcessor
{
    private readonly ITelemetryReadingRepository _readingRepository;
    private readonly IFuelAlertRepository _fuelAlertRepository;
    private readonly IMachineStateCache _machineStateCache;
    private readonly MachineStatusClassifier _statusClassifier;
    private readonly FuelAnomalyDetector _fuelAnomalyDetector;
    private readonly ILogger<ReadingBatchProcessor> _logger;

    public ReadingBatchProcessor(
        ITelemetryReadingRepository readingRepository,
        IFuelAlertRepository fuelAlertRepository,
        IMachineStateCache machineStateCache,
        MachineStatusClassifier statusClassifier,
        FuelAnomalyDetector fuelAnomalyDetector,
        ILogger<ReadingBatchProcessor> logger)
    {
        _readingRepository = readingRepository;
        _fuelAlertRepository = fuelAlertRepository;
        _machineStateCache = machineStateCache;
        _statusClassifier = statusClassifier;
        _fuelAnomalyDetector = fuelAnomalyDetector;
        _logger = logger;
    }

    public async Task ProcessAsync(ReadingBatchMessage batch, CancellationToken cancellationToken = default)
    {
        if (batch.Readings is null)
            throw new ArgumentException("Batch readings collection must not be null.", nameof(batch));

        _logger.LogInformation(
            "Batch received for machine {MachineId} with {ReadingCount} reading(s)",
            batch.MachineId,
            batch.Readings.Count);

        if (batch.Readings.Count == 0)
            return;

        // Order chronologically by collection timestamp so shuffled offline batches
        // evaluate fuel anomalies in the exact order events happened on the machine.
        var orderedReadings = batch.Readings
            .Select(ToReading)
            .OrderBy(r => r.CollectedAtUtc)
            .ToList();

        foreach (var reading in orderedReadings)
        {
            await ProcessReadingAsync(reading, cancellationToken);
        }

        // Always apply compare-and-set with the newest reading per machine in the batch:
        // even on retry after a transient Redis outage, CAS is idempotent and heals stale cache.
        foreach (var newestByMachine in orderedReadings
            .GroupBy(r => r.MachineId)
            .Select(g => g.Last()))
        {
            await RefreshLastStateAsync(newestByMachine, cancellationToken);
        }
    }

    private static TelemetryReading ToReading(TelemetryReadingMessage message)
    {
        var collectedAtUtc = message.CollectedAtUtc.Kind switch
        {
            DateTimeKind.Utc => message.CollectedAtUtc,
            DateTimeKind.Local => message.CollectedAtUtc.ToUniversalTime(),
            _ => DateTime.SpecifyKind(message.CollectedAtUtc, DateTimeKind.Utc)
        };

        return TelemetryReading.Create(
            message.Id,
            message.MachineId,
            collectedAtUtc,
            message.Latitude,
            message.Longitude,
            message.HourMeter,
            message.Rpm,
            message.FuelLevelPercent);
    }

    private async Task ProcessReadingAsync(TelemetryReading reading, CancellationToken cancellationToken)
    {
        var inserted = await _readingRepository.TryInsertAsync(reading, cancellationToken);
        if (!inserted)
        {
            // Even if the reading was inserted before a retry, ensure an anomaly alert wasn't missed.
            if (reading.Rpm == 0 && !await _fuelAlertRepository.ExistsForCurrentReadingAsync(reading.Id, cancellationToken))
            {
                await DetectFuelAnomalyAsync(reading, cancellationToken);
            }
            return;
        }

        await DetectFuelAnomalyAsync(reading, cancellationToken);
    }

    private async Task DetectFuelAnomalyAsync(TelemetryReading reading, CancellationToken cancellationToken)
    {
        if (reading.Rpm != 0)
            return;

        var windowStart = reading.CollectedAtUtc - _fuelAnomalyDetector.Window;
        var priorReadings = await _readingRepository.GetWindowBeforeAsync(
            reading.MachineId,
            windowStart,
            reading.CollectedAtUtc,
            cancellationToken);

        var triggering = _fuelAnomalyDetector.FindTriggeringReading(priorReadings, reading);
        if (triggering is null)
            return;

        var alert = FuelAlert.Create(reading.MachineId, triggering, reading, DateTime.UtcNow);
        await _fuelAlertRepository.AddAsync(alert, cancellationToken);

        _logger.LogWarning(
            "Fuel alert generated for machine {MachineId}: dropped {Drop:F1} points between {PreviousTime:O} and {CurrentTime:O}",
            reading.MachineId,
            alert.DropPercentPoints,
            triggering.CollectedAtUtc,
            reading.CollectedAtUtc);
    }

    private async Task RefreshLastStateAsync(TelemetryReading reading, CancellationToken cancellationToken)
    {
        var status = _statusClassifier.Classify(reading.Rpm);
        var state = MachineLastState.FromReading(reading, status);

        var updated = await _machineStateCache.SetIfNewerAsync(state, cancellationToken);
        if (!updated)
        {
            _logger.LogInformation(
                "Reading {ReadingId} for machine {MachineId} arrived late; cached state is already newer",
                reading.Id,
                reading.MachineId);
        }
    }
}
