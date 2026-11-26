using System.Text;
using System.Text.Json;
using FrotaEmCampo.Infrastructure.Messaging.Contracts;
using FrotaEmCampo.Infrastructure.Options;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace FrotaEmCampo.Infrastructure.Messaging;

public class RabbitMqReadingBatchPublisher : IReadingBatchPublisher
{
    private readonly IRabbitMqConnection _connection;
    private readonly RabbitMqOptions _options;

    public RabbitMqReadingBatchPublisher(IRabbitMqConnection connection, IOptions<RabbitMqOptions> options)
    {
        _connection = connection;
        _options = options.Value;
    }

    public async Task PublishAsync(ReadingBatchMessage batch, CancellationToken cancellationToken = default)
    {
        await using var channel = await _connection.CreateChannelAsync(cancellationToken);
        await RabbitMqTopology.DeclareAsync(channel, _options, cancellationToken);

        var body = JsonSerializer.SerializeToUtf8Bytes(batch);

        var properties = new BasicProperties
        {
            Persistent = true,
            ContentType = "application/json"
        };

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: _options.ReadingsQueue,
            mandatory: false,
            basicProperties: properties,
            body: body,
            cancellationToken: cancellationToken);
    }
}
