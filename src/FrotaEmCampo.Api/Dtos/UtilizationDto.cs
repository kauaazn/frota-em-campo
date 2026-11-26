namespace FrotaEmCampo.Api.Dtos;

public record UtilizationDto(
    Guid MachineId,
    DateOnly Date,
    double OperatingHours,
    double IdleHours,
    double OffHours);
