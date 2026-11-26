namespace FrotaEmCampo.Api.Dtos;

public record AlertDto(
    Guid Id,
    Guid MachineId,
    DateTime PreviousCollectedAtUtc,
    DateTime CurrentCollectedAtUtc,
    double PreviousFuelLevelPercent,
    double CurrentFuelLevelPercent,
    double DropPercentPoints,
    DateTime CreatedAtUtc);
