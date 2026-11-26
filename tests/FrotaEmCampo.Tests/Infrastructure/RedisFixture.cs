using StackExchange.Redis;
using Testcontainers.Redis;

namespace FrotaEmCampo.Tests.Infrastructure;

public sealed class RedisFixture : IAsyncLifetime
{
    private RedisContainer? _container;
    private IConnectionMultiplexer? _multiplexer;

    public async Task InitializeAsync()
    {
        if (!DockerAvailability.IsAvailable)
            return;

        _container = new RedisBuilder("redis:7-alpine").Build();
        await _container.StartAsync();
        _multiplexer = await ConnectionMultiplexer.ConnectAsync(_container.GetConnectionString());
    }

    public IConnectionMultiplexer Multiplexer => _multiplexer!;

    public async Task DisposeAsync()
    {
        if (_multiplexer is not null)
            await _multiplexer.DisposeAsync();

        if (_container is not null)
            await _container.DisposeAsync();
    }
}
