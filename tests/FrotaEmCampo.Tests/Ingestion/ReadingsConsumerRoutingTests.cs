using System.Text;
using System.Text.Json;
using FrotaEmCampo.Ingestion.Messaging;

namespace FrotaEmCampo.Tests.Ingestion;

public class ReadingsConsumerRoutingTests
{
    [Fact]
    public void GetRetryCount_ParsesIntLongBytesStringAndHandlesInvalidSafely()
    {
        Assert.Equal(0, ReadingsConsumerHostedService.GetRetryCount(null));
        Assert.Equal(0, ReadingsConsumerHostedService.GetRetryCount(new Dictionary<string, object?>()));
        Assert.Equal(2, ReadingsConsumerHostedService.GetRetryCount(new Dictionary<string, object?> { ["x-retry-count"] = 2 }));
        Assert.Equal(3, ReadingsConsumerHostedService.GetRetryCount(new Dictionary<string, object?> { ["x-retry-count"] = 3L }));
        Assert.Equal(4, ReadingsConsumerHostedService.GetRetryCount(new Dictionary<string, object?> { ["x-retry-count"] = Encoding.UTF8.GetBytes("4") }));
        Assert.Equal(0, ReadingsConsumerHostedService.GetRetryCount(new Dictionary<string, object?> { ["x-retry-count"] = Encoding.UTF8.GetBytes("not-a-number") }));
        Assert.Equal(0, ReadingsConsumerHostedService.GetRetryCount(new Dictionary<string, object?> { ["x-retry-count"] = -5 }));
    }

    [Fact]
    public void IsPermanentFailure_DistinguishesPermanentFromTransientErrors()
    {
        Assert.True(ReadingsConsumerHostedService.IsPermanentFailure(new ArgumentException("null readings")));
        Assert.True(ReadingsConsumerHostedService.IsPermanentFailure(new JsonException("bad json")));
        Assert.False(ReadingsConsumerHostedService.IsPermanentFailure(new TimeoutException("transient db timeout")));
    }
}
