using FrotaEmCampo.Infrastructure.Options;
using RabbitMQ.Client;

namespace FrotaEmCampo.Infrastructure.Messaging;

/// <summary>
/// Declares the three queues the readings pipeline needs. Declaration is idempotent, so both
/// the Simulator (producer) and the Ingestion worker (consumer) call it before using the queues.
///
/// telemetry.readings        - main queue, consumed by the Ingestion worker.
/// telemetry.readings.retry  - holding queue with a TTL; when a message's TTL expires it is
///                             dead-lettered back onto the main queue, giving a delayed retry
///                             without a background timer in application code.
/// telemetry.readings.dlq    - final resting place for messages that exhausted their retries,
///                             or that could not be parsed at all.
/// </summary>
public static class RabbitMqTopology
{
    public static async Task DeclareAsync(IChannel channel, RabbitMqOptions options, CancellationToken cancellationToken = default)
    {
        await channel.QueueDeclareAsync(
            queue: options.ReadingsQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: cancellationToken);

        await channel.QueueDeclareAsync(
            queue: options.ReadingsRetryQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: new Dictionary<string, object?>
            {
                ["x-message-ttl"] = options.RetryDelayMilliseconds,
                ["x-dead-letter-exchange"] = string.Empty,
                ["x-dead-letter-routing-key"] = options.ReadingsQueue
            },
            cancellationToken: cancellationToken);

        await channel.QueueDeclareAsync(
            queue: options.ReadingsDeadLetterQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: cancellationToken);
    }
}
