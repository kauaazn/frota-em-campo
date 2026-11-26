using FrotaEmCampo.Infrastructure.Messaging.Contracts;

namespace FrotaEmCampo.Infrastructure.Messaging;

public interface IReadingBatchPublisher
{
    Task PublishAsync(ReadingBatchMessage batch, CancellationToken cancellationToken = default);
}
