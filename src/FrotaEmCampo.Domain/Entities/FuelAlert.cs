namespace FrotaEmCampo.Domain.Entities;

/// <summary>
/// Raised when a machine's fuel level drops sharply while stopped, a pattern consistent
/// with theft or a leak rather than normal consumption while working.
/// </summary>
public class FuelAlert
{
    public Guid Id { get; set; }
    public Guid MachineId { get; set; }

    public Guid PreviousReadingId { get; set; }
    public Guid CurrentReadingId { get; set; }

    public DateTime PreviousCollectedAtUtc { get; set; }
    public DateTime CurrentCollectedAtUtc { get; set; }

    public double PreviousFuelLevelPercent { get; set; }
    public double CurrentFuelLevelPercent { get; set; }

    public double DropPercentPoints => PreviousFuelLevelPercent - CurrentFuelLevelPercent;

    public DateTime CreatedAtUtc { get; set; }

    public static FuelAlert Create(
        Guid machineId,
        TelemetryReading previous,
        TelemetryReading current,
        DateTime createdAtUtc) => new()
    {
        Id = Guid.NewGuid(),
        MachineId = machineId,
        PreviousReadingId = previous.Id,
        CurrentReadingId = current.Id,
        PreviousCollectedAtUtc = previous.CollectedAtUtc,
        CurrentCollectedAtUtc = current.CollectedAtUtc,
        PreviousFuelLevelPercent = previous.FuelLevelPercent,
        CurrentFuelLevelPercent = current.FuelLevelPercent,
        CreatedAtUtc = createdAtUtc
    };
}
