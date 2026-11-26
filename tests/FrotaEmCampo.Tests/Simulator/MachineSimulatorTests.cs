using FrotaEmCampo.Domain;
using FrotaEmCampo.Simulator;
using FrotaEmCampo.Simulator.Options;

namespace FrotaEmCampo.Tests.Simulator;

public class MachineSimulatorTests
{
    private static MachineSimulator CreateSut(SimulatorOptions options, Random random) =>
        new(SeedMachines.All[0], options, random);

    [Fact]
    public void Tick_WhileOnline_PublishesSingleReadingImmediately()
    {
        var options = new SimulatorOptions { GoOfflineProbability = 0, ComeOnlineProbability = 0 };
        var sut = CreateSut(options, new Random(1));

        var batch = sut.Tick(DateTime.UtcNow);

        Assert.NotNull(batch);
        Assert.Single(batch!);
        Assert.True(sut.IsOnline);
    }

    [Fact]
    public void Tick_GoesOffline_BuffersReadingAndPublishesNothing()
    {
        var options = new SimulatorOptions { GoOfflineProbability = 1, ComeOnlineProbability = 0 };
        var sut = CreateSut(options, new Random(1));

        var batch = sut.Tick(DateTime.UtcNow);

        Assert.Null(batch);
        Assert.False(sut.IsOnline);
    }

    [Fact]
    public void Tick_Reconnects_FlushesBufferedReadingsPlusCurrentOneAsSingleBatch()
    {
        var options = new SimulatorOptions { GoOfflineProbability = 1, ComeOnlineProbability = 0 };
        var sut = CreateSut(options, new Random(1));

        var t0 = new DateTime(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);
        var offlineBatch1 = sut.Tick(t0);
        var offlineBatch2 = sut.Tick(t0.AddSeconds(5));
        Assert.Null(offlineBatch1);
        Assert.Null(offlineBatch2);

        options.GoOfflineProbability = 0;
        options.ComeOnlineProbability = 1;

        var reconnectBatch = sut.Tick(t0.AddSeconds(10));

        Assert.NotNull(reconnectBatch);
        Assert.Equal(3, reconnectBatch!.Count);
        Assert.True(sut.IsOnline);

        // Readings collected while offline keep their original (past) collection timestamps.
        Assert.Equal(t0, reconnectBatch[0].CollectedAtUtc);
        Assert.Equal(t0.AddSeconds(5), reconnectBatch[1].CollectedAtUtc);
        Assert.Equal(t0.AddSeconds(10), reconnectBatch[2].CollectedAtUtc);
    }

    [Fact]
    public void Tick_AfterFlush_BufferDoesNotRepeatOnNextOnlineTick()
    {
        var options = new SimulatorOptions { GoOfflineProbability = 1, ComeOnlineProbability = 0 };
        var sut = CreateSut(options, new Random(1));
        var t0 = DateTime.UtcNow;

        sut.Tick(t0);
        options.GoOfflineProbability = 0;
        options.ComeOnlineProbability = 1;
        var flushed = sut.Tick(t0.AddSeconds(5));

        var nextBatch = sut.Tick(t0.AddSeconds(10));

        Assert.Equal(2, flushed!.Count);
        Assert.Single(nextBatch!);
    }
}
