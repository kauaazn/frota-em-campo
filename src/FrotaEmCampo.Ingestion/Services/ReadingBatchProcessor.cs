using FrotaEmCampo.Domain.Entities;
using FrotaEmCampo.Domain.Rules;
using FrotaEmCampo.Infrastructure.Caching;
using FrotaEmCampo.Infrastructure.Messaging.Contracts;
using FrotaEmCampo.Infrastructure.Persistence.Repositories;
using Microsoft.Extensions.Logging;

namespace FrotaEmCampo.Ingestion.Services;

/// <summary>
/// Turns one batch of readings (possibly out of order, possibly containing duplicates) into
/// durable state: each reading is inserted idempotently, checked for a fuel anomaly against
/// its chronological predecessor, and used to refresh the machine's cached last-known state.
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
        _logger.LogInformation(
            "Batch received for machine {MachineId} with {ReadingCount} reading(s)",
            batch.MachineId,
            batch.Readings.Count);

        foreach (var message in batch.Readings)
        {
            await ProcessReadingAsync(message, cancellationToken);
        }
    }

    private async Task ProcessReadingAsync(TelemetryReadingMessage message, CancellationToken cancellationToken)
    {
        var reading = TelemetryReading.Create(
            message.Id,
            message.MachineId,
            message.CollectedAtUtc,
            message.Latitude,
            message.Longitude,
            message.HourMeter,
            message.Rpm,
            message.FuelLevelPercent);

        var inserted = await _readingRepository.TryInsertAsync(reading, cancellationToken);
        if (!inserted)
        {
            // Already logged by the repository; nothing else to do for a duplicate.
            return;
        }

        await DetectFuelAnomalyAsync(reading, cancellationToken);
        await RefreshLastStateAsync(reading, cancellationToken);
    }

    private async Task DetectFuelAnomalyAsync(TelemetryReading reading, CancellationToken cancellationToken)
    {
        var previous = await _readingRepository.GetLatestBeforeAsync(reading.MachineId, reading.CollectedAtUtc, cancellationToken);
        if (previous is null)
            return;

        if (!_fuelAnomalyDetector.IsAnomalous(previous, reading))
            return;

        var alert = FuelAlert.Create(reading.MachineId, previous, reading, DateTime.UtcNow);
        await _fuelAlertRepository.AddAsync(alert, cancellationToken);

        _logger.LogWarning(
            "Fuel alert generated for machine {MachineId}: dropped {Drop:F1} points between {PreviousTime:O} and {CurrentTime:O}",
            reading.MachineId,
            alert.DropPercentPoints,
            previous.CollectedAtUtc,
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
