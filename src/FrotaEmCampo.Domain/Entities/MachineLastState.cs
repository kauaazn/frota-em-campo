using FrotaEmCampo.Domain.Enums;

namespace FrotaEmCampo.Domain.Entities;

/// <summary>
/// Latest known snapshot of a machine, cached in Redis so the API can answer
/// "where is this machine right now" without scanning the readings table.
/// </summary>
public class MachineLastState
{
    public Guid MachineId { get; set; }
    public DateTime CollectedAtUtc { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public double HourMeter { get; set; }
    public int Rpm { get; set; }
    public double FuelLevelPercent { get; set; }
    public MachineStatus Status { get; set; }

    public static MachineLastState FromReading(TelemetryReading reading, MachineStatus status) => new()
    {
        MachineId = reading.MachineId,
        CollectedAtUtc = reading.CollectedAtUtc,
        Latitude = reading.Latitude,
        Longitude = reading.Longitude,
        HourMeter = reading.HourMeter,
        Rpm = reading.Rpm,
        FuelLevelPercent = reading.FuelLevelPercent,
        Status = status
    };
}
