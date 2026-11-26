namespace FrotaEmCampo.Infrastructure.Messaging.Contracts;

/// <summary>Wire format of a single reading, as published to and consumed from RabbitMQ.</summary>
public record TelemetryReadingMessage(
    Guid Id,
    Guid MachineId,
    DateTime CollectedAtUtc,
    double Latitude,
    double Longitude,
    double HourMeter,
    int Rpm,
    double FuelLevelPercent);
