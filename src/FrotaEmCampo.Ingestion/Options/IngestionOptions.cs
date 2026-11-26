using FrotaEmCampo.Domain.Rules;

namespace FrotaEmCampo.Ingestion.Options;

public class IngestionOptions
{
    public const string SectionName = "Ingestion";

    /// <summary>How many times a failed batch is retried (via the delayed retry queue) before it is sent to the dead-letter queue.</summary>
    public int MaxRetryCount { get; set; } = 3;

    public int IdleRpmThreshold { get; set; } = MachineStatusClassifier.DefaultIdleRpmThreshold;

    public double FuelDropThresholdPercentPoints { get; set; } = FuelAnomalyDetector.DefaultDropThresholdPercentPoints;

    public int FuelAnomalyWindowMinutes { get; set; } = (int)FuelAnomalyDetector.DefaultWindow.TotalMinutes;

    public ushort PrefetchCount { get; set; } = 16;
}
