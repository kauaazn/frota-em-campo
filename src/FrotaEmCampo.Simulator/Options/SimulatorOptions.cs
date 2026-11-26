namespace FrotaEmCampo.Simulator.Options;

public class SimulatorOptions
{
    public const string SectionName = "Simulator";

    /// <summary>How often (in simulated machine time) each machine takes a reading.</summary>
    public int TickIntervalSeconds { get; set; } = 5;

    /// <summary>Chance, per tick, that a currently-connected machine loses signal.</summary>
    public double GoOfflineProbability { get; set; } = 0.05;

    /// <summary>Chance, per tick, that a currently-offline machine regains signal.</summary>
    public double ComeOnlineProbability { get; set; } = 0.25;

    /// <summary>Chance, per published batch, that it contains an intentional duplicate reading.</summary>
    public double DuplicateReadingProbability { get; set; } = 0.2;

    /// <summary>Chance, per published batch with more than one reading, that its order is shuffled.</summary>
    public double ShuffleBatchProbability { get; set; } = 0.25;

    /// <summary>Chance, per tick a stopped machine is simulated, of an abrupt fuel drop (theft/leak scenario).</summary>
    public double FuelTheftInjectionProbability { get; set; } = 0.03;
}
