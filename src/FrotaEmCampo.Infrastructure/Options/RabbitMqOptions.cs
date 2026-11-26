namespace FrotaEmCampo.Infrastructure.Options;

public class RabbitMqOptions
{
    public const string SectionName = "RabbitMq";

    public string HostName { get; set; } = "localhost";
    public int Port { get; set; } = 5672;
    public string UserName { get; set; } = "guest";
    public string Password { get; set; } = "guest";
    public string VirtualHost { get; set; } = "/";

    public string ReadingsQueue { get; set; } = "telemetry.readings";
    public string ReadingsRetryQueue { get; set; } = "telemetry.readings.retry";
    public string ReadingsDeadLetterQueue { get; set; } = "telemetry.readings.dlq";

    /// <summary>How long a message waits in the retry queue before falling back to the main queue.</summary>
    public int RetryDelayMilliseconds { get; set; } = 5000;
}
