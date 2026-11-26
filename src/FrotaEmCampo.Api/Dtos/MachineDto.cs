using FrotaEmCampo.Domain.Enums;

namespace FrotaEmCampo.Api.Dtos;

public record MachineDto(
    Guid Id,
    string Name,
    MachineType Type,
    MachineLastStateDto? LastState);

public record MachineLastStateDto(
    DateTime CollectedAtUtc,
    double Latitude,
    double Longitude,
    double HourMeter,
    int Rpm,
    double FuelLevelPercent,
    MachineStatus Status);
