using FrotaEmCampo.Infrastructure.Messaging.Contracts;
using FrotaEmCampo.Simulator;
using FrotaEmCampo.Simulator.Options;

namespace FrotaEmCampo.Tests.Simulator;

public class NetworkChaosTests
{
    private static TelemetryReadingMessage Reading(DateTime t) =>
        new(Guid.NewGuid(), Guid.NewGuid(), t, 0, 0, 0, 1000, 80);

    [Fact]
    public void Apply_DuplicateProbabilityOne_AddsExactlyOneDuplicate()
    {
        var options = new SimulatorOptions { DuplicateReadingProbability = 1, ShuffleBatchProbability = 0 };
        var baseTime = DateTime.UtcNow;
        var readings = new[] { Reading(baseTime), Reading(baseTime.AddSeconds(5)) };

        var result = NetworkChaos.Apply(readings, options, new Random(42));

        Assert.Equal(3, result.Count);
        var ids = result.Select(r => r.Id).ToList();
        Assert.True(ids.Distinct().Count() == 2, "exactly one id should repeat");
    }

    [Fact]
    public void Apply_NoChaosConfigured_ReturnsSameReadingsUnmodified()
    {
        var options = new SimulatorOptions { DuplicateReadingProbability = 0, ShuffleBatchProbability = 0 };
        var baseTime = DateTime.UtcNow;
        var readings = new[] { Reading(baseTime), Reading(baseTime.AddSeconds(5)), Reading(baseTime.AddSeconds(10)) };

        var result = NetworkChaos.Apply(readings, options, new Random(42));

        Assert.Equal(readings, result);
    }

    [Fact]
    public void Apply_ShuffleProbabilityOne_KeepsSameElementsPossiblyReordered()
    {
        var options = new SimulatorOptions { DuplicateReadingProbability = 0, ShuffleBatchProbability = 1 };
        var baseTime = DateTime.UtcNow;
        var readings = new[] { Reading(baseTime), Reading(baseTime.AddSeconds(5)), Reading(baseTime.AddSeconds(10)) };

        var result = NetworkChaos.Apply(readings, options, new Random(42));

        Assert.Equal(readings.Length, result.Count);
        Assert.Equal(readings.Select(r => r.Id).OrderBy(id => id), result.Select(r => r.Id).OrderBy(id => id));
    }

    [Fact]
    public void Apply_SingleReadingBatch_IsNeverShuffled()
    {
        var options = new SimulatorOptions { DuplicateReadingProbability = 0, ShuffleBatchProbability = 1 };
        var readings = new[] { Reading(DateTime.UtcNow) };

        var result = NetworkChaos.Apply(readings, options, new Random(42));

        Assert.Equal(readings, result);
    }
}
