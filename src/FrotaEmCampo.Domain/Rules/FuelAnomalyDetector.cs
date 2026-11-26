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
}
