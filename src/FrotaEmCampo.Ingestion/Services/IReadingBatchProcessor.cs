using FrotaEmCampo.Infrastructure.Messaging.Contracts;

namespace FrotaEmCampo.Ingestion.Services;

public interface IReadingBatchProcessor
{
    Task ProcessAsync(ReadingBatchMessage batch, CancellationToken cancellationToken = default);
}
