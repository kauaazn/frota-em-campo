namespace FrotaEmCampo.Infrastructure.Messaging.Contracts;

/// <summary>
/// A batch published by the Simulator when a machine reconnects after being offline.
/// The readings inside are not guaranteed to be ordered or free of duplicates on purpose.
/// </summary>
public record ReadingBatchMessage(
    Guid MachineId,
    IReadOnlyList<TelemetryReadingMessage> Readings);
