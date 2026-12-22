using System.Text.Json;
using FrotaEmCampo.Infrastructure.Messaging.Contracts;
using FrotaEmCampo.Infrastructure.Options;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace FrotaEmCampo.Infrastructure.Messaging;

public sealed class RabbitMqReadingBatchPublisher : IReadingBatchPublisher, IAsyncDisposable
{
    private readonly IRabbitMqConnection _connection;
    private readonly RabbitMqOptions _options;
    private readonly SemaphoreSlim _channelLock = new(1, 1);

    private IChannel? _channel;
    private bool _topologyDeclared;

    public RabbitMqReadingBatchPublisher(IRabbitMqConnection connection, IOptions<RabbitMqOptions> options)
    {
        _connection = connection;
        _options = options.Value;
    }

    public async Task PublishAsync(ReadingBatchMessage batch, CancellationToken cancellationToken = default)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(batch);
        var properties = new BasicProperties
        {
            Persistent = true,
            ContentType = "application/json"
        };

        await _channelLock.WaitAsync(cancellationToken);
        try
        {
            var channel = await EnsureChannelAsync(cancellationToken);
            await channel.BasicPublishAsync(
                exchange: string.Empty,
                routingKey: _options.ReadingsQueue,
                mandatory: false,
                basicProperties: properties,
                body: body,
                cancellationToken: cancellationToken);
        }
        finally
        {
            _channelLock.Release();
        }
    }

    private async Task<IChannel> EnsureChannelAsync(CancellationToken cancellationToken)
    {
        if (_channel is not null && _channel.IsOpen)
            return _channel;

        if (_channel is not null)
        {
            await _channel.DisposeAsync();
            _channel = null;
            _topologyDeclared = false;
        }

        _channel = await _connection.CreateChannelAsync(cancellationToken);
        if (!_topologyDeclared)
        {
            await RabbitMqTopology.DeclareAsync(_channel, _options, cancellationToken);
            _topologyDeclared = true;
        }

        return _channel;
    }

    public async ValueTask DisposeAsync()
    {
        await _channelLock.WaitAsync();
        try
        {
            if (_channel is not null)
            {
                await _channel.DisposeAsync();
                _channel = null;
            }
        }
        finally
        {
            _channelLock.Release();
            _channelLock.Dispose();
        }
    }
}
