using System.Text;
using System.Text.Json;
using FrotaEmCampo.Infrastructure.Messaging;
using FrotaEmCampo.Infrastructure.Messaging.Contracts;
using FrotaEmCampo.Infrastructure.Options;
using FrotaEmCampo.Ingestion.Options;
using FrotaEmCampo.Ingestion.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace FrotaEmCampo.Ingestion.Messaging;

/// <summary>
/// Consumes the readings queue with manual ack. A batch that fails is republished to a
/// delayed retry queue a limited number of times (tracked via the "x-retry-count" header);
/// once exhausted, or if the body can't even be parsed, it goes to the dead-letter queue.
/// This class only moves messages around - all business logic lives in <see cref="IReadingBatchProcessor"/>.
/// </summary>
public class ReadingsConsumerHostedService : BackgroundService
{
    private const string RetryCountHeader = "x-retry-count";

    private readonly IRabbitMqConnection _connection;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly RabbitMqOptions _rabbitMqOptions;
    private readonly IngestionOptions _ingestionOptions;
    private readonly ILogger<ReadingsConsumerHostedService> _logger;

    private IChannel? _channel;

    public ReadingsConsumerHostedService(
        IRabbitMqConnection connection,
        IServiceScopeFactory scopeFactory,
        IOptions<RabbitMqOptions> rabbitMqOptions,
        IOptions<IngestionOptions> ingestionOptions,
        ILogger<ReadingsConsumerHostedService> logger)
    {
        _connection = connection;
        _scopeFactory = scopeFactory;
        _rabbitMqOptions = rabbitMqOptions.Value;
        _ingestionOptions = ingestionOptions.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _channel = await _connection.CreateChannelAsync(stoppingToken);
        await RabbitMqTopology.DeclareAsync(_channel, _rabbitMqOptions, stoppingToken);
        await _channel.BasicQosAsync(0, _ingestionOptions.PrefetchCount, global: false, stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.ReceivedAsync += OnMessageReceivedAsync;

        await _channel.BasicConsumeAsync(
            queue: _rabbitMqOptions.ReadingsQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        _logger.LogInformation("Listening for readings on queue {Queue}", _rabbitMqOptions.ReadingsQueue);

        await Task.Delay(Timeout.Infinite, stoppingToken).ContinueWith(_ => { }, TaskScheduler.Default);
    }

    private async Task OnMessageReceivedAsync(object sender, BasicDeliverEventArgs args)
    {
        var channel = (IChannel)((AsyncEventingBasicConsumer)sender).Channel;
        var body = args.Body.ToArray();

        ReadingBatchMessage? batch;
        try
        {
            batch = JsonSerializer.Deserialize<ReadingBatchMessage>(body);
        }
        catch (JsonException ex)
        {
            _logger.LogError(ex, "Message could not be parsed; sending straight to the dead-letter queue");
            await PublishAsync(channel, _rabbitMqOptions.ReadingsDeadLetterQueue, body, retryCount: null);
            await channel.BasicAckAsync(args.DeliveryTag, multiple: false);
            return;
        }

        if (batch is null)
        {
            _logger.LogError("Message deserialized to null; sending to the dead-letter queue");
            await PublishAsync(channel, _rabbitMqOptions.ReadingsDeadLetterQueue, body, retryCount: null);
            await channel.BasicAckAsync(args.DeliveryTag, multiple: false);
            return;
        }

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var processor = scope.ServiceProvider.GetRequiredService<IReadingBatchProcessor>();
            await processor.ProcessAsync(batch);

            await channel.BasicAckAsync(args.DeliveryTag, multiple: false);
        }
        catch (Exception ex)
        {
            await HandleProcessingFailureAsync(channel, args, body, ex);
        }
    }

    private async Task HandleProcessingFailureAsync(IChannel channel, BasicDeliverEventArgs args, byte[] body, Exception ex)
    {
        var retryCount = GetRetryCount(args.BasicProperties.Headers);

        if (retryCount < _ingestionOptions.MaxRetryCount)
        {
            _logger.LogWarning(
                ex,
                "Processing failed (attempt {Attempt}/{MaxAttempts}); scheduling retry",
                retryCount + 1,
                _ingestionOptions.MaxRetryCount);

            await PublishAsync(channel, _rabbitMqOptions.ReadingsRetryQueue, body, retryCount + 1);
        }
        else
        {
            _logger.LogError(
                ex,
                "Processing failed after {MaxAttempts} attempt(s); sending to the dead-letter queue",
                _ingestionOptions.MaxRetryCount);

            await PublishAsync(channel, _rabbitMqOptions.ReadingsDeadLetterQueue, body, retryCount: null);
        }

        await channel.BasicAckAsync(args.DeliveryTag, multiple: false);
    }

    private static int GetRetryCount(IDictionary<string, object?>? headers)
    {
        if (headers is null || !headers.TryGetValue(RetryCountHeader, out var value) || value is null)
            return 0;

        return value switch
        {
            int i => i,
            long l => (int)l,
            byte[] bytes => int.Parse(Encoding.UTF8.GetString(bytes)),
            _ => 0
        };
    }

    private static async Task PublishAsync(IChannel channel, string queue, byte[] body, int? retryCount)
    {
        var properties = new BasicProperties
        {
            Persistent = true,
            ContentType = "application/json"
        };

        if (retryCount is not null)
        {
            properties.Headers = new Dictionary<string, object?> { [RetryCountHeader] = retryCount.Value };
        }

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: queue,
            mandatory: false,
            basicProperties: properties,
            body: body);
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);

        if (_channel is not null)
            await _channel.DisposeAsync();
    }
}
