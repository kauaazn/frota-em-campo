namespace FrotaEmCampo.Api.Dtos;

public record ReadingDto(
    Guid Id,
    Guid MachineId,
    DateTime CollectedAtUtc,
    double Latitude,
    double Longitude,
    double HourMeter,
    int Rpm,
    double FuelLevelPercent);
