using FrotaEmCampo.Domain.Entities;
using FrotaEmCampo.Domain.Enums;
using FrotaEmCampo.Infrastructure.Caching;
using FrotaEmCampo.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace FrotaEmCampo.Tests.Infrastructure;

/// <summary>
/// Exercises the real "only update if newer" compare-and-set against a real Redis, including
/// the case a unit test alone can't prove: the check and the write happen atomically.
/// </summary>
public class RedisMachineStateCacheTests : IClassFixture<RedisFixture>
{
    private readonly RedisMachineStateCache _sut;
    private readonly Guid _machineId = Guid.NewGuid();
    private static readonly DateTime BaseTime = new(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);

    public RedisMachineStateCacheTests(RedisFixture fixture)
    {
        _sut = new RedisMachineStateCache(fixture.Multiplexer, Options.Create(new RedisOptions
        {
            KeyPrefix = $"test:{Guid.NewGuid()}:"
        }));
    }

    private MachineLastState State(DateTime collectedAt, int rpm = 1200) => new()
    {
        MachineId = _machineId,
        CollectedAtUtc = collectedAt,
        Rpm = rpm,
        FuelLevelPercent = 80,
        Status = MachineStatus.Operating
    };

    [DockerFact]
    public async Task SetIfNewerAsync_FirstWrite_Succeeds()
    {
        var updated = await _sut.SetIfNewerAsync(State(BaseTime));

        Assert.True(updated);
        var stored = await _sut.GetAsync(_machineId);
        Assert.Equal(BaseTime, stored!.CollectedAtUtc);
    }

    [DockerFact]
    public async Task SetIfNewerAsync_OlderReadingArrivesLate_IsRejected()
    {
        await _sut.SetIfNewerAsync(State(BaseTime));

        var updated = await _sut.SetIfNewerAsync(State(BaseTime.AddMinutes(-5), rpm: 0));

        Assert.False(updated);
        var stored = await _sut.GetAsync(_machineId);
        Assert.Equal(BaseTime, stored!.CollectedAtUtc);
        Assert.Equal(1200, stored.Rpm);
    }

    [DockerFact]
    public async Task SetIfNewerAsync_NewerReadingArrives_Overwrites()
    {
        await _sut.SetIfNewerAsync(State(BaseTime));

        var updated = await _sut.SetIfNewerAsync(State(BaseTime.AddMinutes(5), rpm: 0));

        Assert.True(updated);
        var stored = await _sut.GetAsync(_machineId);
        Assert.Equal(BaseTime.AddMinutes(5), stored!.CollectedAtUtc);
        Assert.Equal(0, stored.Rpm);
    }

    [DockerFact]
    public async Task SetIfNewerAsync_ConcurrentOutOfOrderWrites_AlwaysRetainsNewest()
    {
        var machineId = Guid.NewGuid();
        var offsets = Enumerable.Range(0, 30).OrderBy(_ => Random.Shared.Next()).ToList();

        var tasks = offsets.Select(min => _sut.SetIfNewerAsync(new MachineLastState
        {
            MachineId = machineId,
            CollectedAtUtc = BaseTime.AddMinutes(min),
            Rpm = min * 100,
            FuelLevelPercent = 90 - min,
            Status = MachineStatus.Operating
        }));

        await Task.WhenAll(tasks);

        var stored = await _sut.GetAsync(machineId);
        Assert.NotNull(stored);
        Assert.Equal(BaseTime.AddMinutes(29), stored!.CollectedAtUtc);
        Assert.Equal(2900, stored.Rpm);
    }
}
