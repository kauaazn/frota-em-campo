using FrotaEmCampo.Domain.Entities;

namespace FrotaEmCampo.Domain.Rules;

/// <summary>
/// Flags a sharp fuel drop while the machine is stopped as a possible theft or leak.
/// A drop while the machine is operating is normal consumption, not an anomaly.
/// </summary>
public class FuelAnomalyDetector
{
    public const double DefaultDropThresholdPercentPoints = 15;
    public static readonly TimeSpan DefaultWindow = TimeSpan.FromMinutes(10);

    private readonly double _dropThresholdPercentPoints;
    private readonly TimeSpan _window;

    public FuelAnomalyDetector(double? dropThresholdPercentPoints = null, TimeSpan? window = null)
    {
        _dropThresholdPercentPoints = dropThresholdPercentPoints ?? DefaultDropThresholdPercentPoints;
        _window = window ?? DefaultWindow;
    }

    public TimeSpan Window => _window;

    /// <summary>
    /// <paramref name="previous"/> and <paramref name="current"/> must be two readings of the
    /// same machine, already ordered by <see cref="TelemetryReading.CollectedAtUtc"/>.
    /// </summary>
    public bool IsAnomalous(TelemetryReading previous, TelemetryReading current)
    {
        if (current.CollectedAtUtc <= previous.CollectedAtUtc)
            return false;

        if (current.CollectedAtUtc - previous.CollectedAtUtc > _window)
            return false;

        if (previous.Rpm != 0 || current.Rpm != 0)
            return false;

        var drop = previous.FuelLevelPercent - current.FuelLevelPercent;
        return drop > _dropThresholdPercentPoints;
    }

    /// <summary>
    /// Evaluates a sliding window of prior readings (within <see cref="Window"/> before
    /// <paramref name="current"/>) so both abrupt single-tick drops and gradual multi-tick
    /// drains while the engine remains continuously off (RPM == 0) are detected.
    /// Returns the peak prior reading that triggers the alert, or null if no anomaly occurred.
    /// </summary>
    public TelemetryReading? FindTriggeringReading(
        IReadOnlyList<TelemetryReading> priorReadings,
        TelemetryReading current)
    {
        if (current.Rpm != 0 || priorReadings.Count == 0)
            return null;

        TelemetryReading? peak = null;

        foreach (var candidate in priorReadings
            .Where(r => r.CollectedAtUtc < current.CollectedAtUtc
                && current.CollectedAtUtc - r.CollectedAtUtc <= _window)
            .OrderByDescending(r => r.CollectedAtUtc))
        {
            // Engine was running at this earlier reading, breaking the continuous stopped span.
            if (candidate.Rpm != 0)
                break;

            if (peak is null || candidate.FuelLevelPercent > peak.FuelLevelPercent)
                peak = candidate;
        }

        if (peak is null)
            return null;

        return peak.FuelLevelPercent - current.FuelLevelPercent > _dropThresholdPercentPoints
            ? peak
            : null;
    }
}
