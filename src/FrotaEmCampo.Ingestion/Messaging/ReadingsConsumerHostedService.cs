using System.Text;
using System.Text.Json;
using FrotaEmCampo.Infrastructure.Messaging;
using FrotaEmCampo.Infrastructure.Messaging.Contracts;
using FrotaEmCampo.Infrastructure.Options;
using FrotaEmCampo.Ingestion.Options;
using FrotaEmCampo.Ingestion.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace FrotaEmCampo.Ingestion.Messaging;

/// <summary>
/// Consumes the readings queue with manual ack. Transient failures are republished to a
/// delayed retry queue up to <see cref="IngestionOptions.MaxRetryCount"/> times (tracked via
/// the "x-retry-count" header); malformed payloads, permanent errors (e.g. FK violation), or
/// exhausted retries are routed to the dead-letter queue with diagnostic headers.
/// </summary>
public class ReadingsConsumerHostedService : BackgroundService
{
    public const string RetryCountHeader = "x-retry-count";
    public const string ErrorTypeHeader = "x-error-type";
    public const string ErrorMessageHeader = "x-error-message";
    public const string FailedAtUtcHeader = "x-failed-at-utc";

    private readonly IRabbitMqConnection _connection;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly RabbitMqOptions _rabbitMqOptions;
    private readonly IngestionOptions _ingestionOptions;
    private readonly ILogger<ReadingsConsumerHostedService> _logger;

    private IChannel? _channel;
    private string? _consumerTag;
    private CancellationToken _stoppingToken;
    private int _inFlight;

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
        _stoppingToken = stoppingToken;
        _channel = await _connection.CreateChannelAsync(stoppingToken);
        await RabbitMqTopology.DeclareAsync(_channel, _rabbitMqOptions, stoppingToken);
        await _channel.BasicQosAsync(0, _ingestionOptions.PrefetchCount, global: false, stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.ReceivedAsync += OnMessageReceivedAsync;

        _consumerTag = await _channel.BasicConsumeAsync(
            queue: _rabbitMqOptions.ReadingsQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        _logger.LogInformation("Listening for readings on queue {Queue}", _rabbitMqOptions.ReadingsQueue);

        await Task.Delay(Timeout.Infinite, stoppingToken).ContinueWith(_ => { }, TaskScheduler.Default);
    }

    private async Task OnMessageReceivedAsync(object sender, BasicDeliverEventArgs args)
    {
        Interlocked.Increment(ref _inFlight);
        try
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
                await PublishToDeadLetterAsync(channel, args.BasicProperties.Headers, body, retryCount: 0, ex);
                await channel.BasicAckAsync(args.DeliveryTag, multiple: false);
                return;
            }

            if (batch is null || batch.Readings is null)
            {
                var ex = new ArgumentException("Batch payload or readings collection is null.");
                _logger.LogError(ex, "Invalid batch payload; sending straight to the dead-letter queue");
                await PublishToDeadLetterAsync(channel, args.BasicProperties.Headers, body, retryCount: 0, ex);
                await channel.BasicAckAsync(args.DeliveryTag, multiple: false);
                return;
            }

            try
            {
                using var scope = _scopeFactory.CreateScope();
                var processor = scope.ServiceProvider.GetRequiredService<IReadingBatchProcessor>();
                await processor.ProcessAsync(batch, _stoppingToken);

                await channel.BasicAckAsync(args.DeliveryTag, multiple: false);
            }
            catch (OperationCanceledException) when (_stoppingToken.IsCancellationRequested)
            {
                // Graceful shutdown: return unacked message to the queue for another worker to pick up.
                await channel.BasicNackAsync(args.DeliveryTag, multiple: false, requeue: true);
            }
            catch (Exception ex)
            {
                await HandleProcessingFailureAsync(channel, args, body, ex);
            }
        }
        finally
        {
            Interlocked.Decrement(ref _inFlight);
        }
    }

    private async Task HandleProcessingFailureAsync(IChannel channel, BasicDeliverEventArgs args, byte[] body, Exception ex)
    {
        var retryCount = GetRetryCount(args.BasicProperties.Headers);

        if (IsPermanentFailure(ex))
        {
            _logger.LogError(ex, "Permanent processing failure ({ErrorType}); sending straight to dead-letter queue", ex.GetType().Name);
            await PublishToDeadLetterAsync(channel, args.BasicProperties.Headers, body, retryCount, ex);
            await channel.BasicAckAsync(args.DeliveryTag, multiple: false);
            return;
        }

        if (retryCount < _ingestionOptions.MaxRetryCount)
        {
            _logger.LogWarning(
                ex,
                "Processing failed (attempt {Attempt}/{MaxAttempts}); scheduling retry",
                retryCount + 1,
                _ingestionOptions.MaxRetryCount);

            await PublishToRetryAsync(channel, args.BasicProperties.Headers, body, retryCount + 1);
        }
        else
        {
            _logger.LogError(
                ex,
                "Processing failed after {MaxAttempts} attempt(s); sending to the dead-letter queue",
                _ingestionOptions.MaxRetryCount);

            await PublishToDeadLetterAsync(channel, args.BasicProperties.Headers, body, retryCount, ex);
        }

        await channel.BasicAckAsync(args.DeliveryTag, multiple: false);
    }

    public static bool IsPermanentFailure(Exception ex) =>
        ex is ArgumentException or JsonException
        || ex is DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation } };

    public static int GetRetryCount(IDictionary<string, object?>? headers)
    {
        if (headers is null || !headers.TryGetValue(RetryCountHeader, out var value) || value is null)
            return 0;

        return value switch
        {
            int i when i >= 0 => i,
            long l when l >= 0 => (int)Math.Min(l, int.MaxValue),
            byte[] bytes when int.TryParse(Encoding.UTF8.GetString(bytes), out var parsed) && parsed >= 0 => parsed,
            string s when int.TryParse(s, out var parsed) && parsed >= 0 => parsed,
            _ => 0
        };
    }

    private async Task PublishToRetryAsync(
        IChannel channel,
        IDictionary<string, object?>? originalHeaders,
        byte[] body,
        int nextRetryCount)
    {
        var headers = CopyHeaders(originalHeaders);
        headers[RetryCountHeader] = nextRetryCount;

        var properties = new BasicProperties
        {
            Persistent = true,
            ContentType = "application/json",
            Headers = headers
        };

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: _rabbitMqOptions.ReadingsRetryQueue,
            mandatory: false,
            basicProperties: properties,
            body: body);
    }

    private async Task PublishToDeadLetterAsync(
        IChannel channel,
        IDictionary<string, object?>? originalHeaders,
        byte[] body,
        int retryCount,
        Exception ex)
    {
        var headers = CopyHeaders(originalHeaders);
        headers[RetryCountHeader] = retryCount;
        headers[ErrorTypeHeader] = ex.GetType().Name;
        headers[ErrorMessageHeader] = ex.Message.Length > 500 ? ex.Message[..500] : ex.Message;
        headers[FailedAtUtcHeader] = DateTime.UtcNow.ToString("O");

        var properties = new BasicProperties
        {
            Persistent = true,
            ContentType = "application/json",
            Headers = headers
        };

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: _rabbitMqOptions.ReadingsDeadLetterQueue,
            mandatory: false,
            basicProperties: properties,
            body: body);
    }

    private static Dictionary<string, object?> CopyHeaders(IDictionary<string, object?>? originalHeaders) =>
        originalHeaders is null
            ? new Dictionary<string, object?>()
            : new Dictionary<string, object?>(originalHeaders);

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_channel is not null && !string.IsNullOrEmpty(_consumerTag) && _channel.IsOpen)
        {
            try
            {
                await _channel.BasicCancelAsync(_consumerTag, cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Ignoring error cancelling RabbitMQ consumer during shutdown");
            }
        }

        await base.StopAsync(cancellationToken);

        // Drain any in-flight message before closing the channel.
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (Volatile.Read(ref _inFlight) > 0 && DateTime.UtcNow < deadline && !cancellationToken.IsCancellationRequested)
        {
            await Task.Delay(50, cancellationToken);
        }

        if (_channel is not null)
            await _channel.DisposeAsync();
    }
}
