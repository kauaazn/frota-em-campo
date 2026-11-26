using FrotaEmCampo.Infrastructure.Messaging.Contracts;
using FrotaEmCampo.Simulator.Options;

namespace FrotaEmCampo.Simulator;

/// <summary>
/// Deliberately corrupts a batch before it goes out, the same way an unreliable link and a
/// naive retry on the real hardware would: a resent reading that was already delivered, and
/// a batch whose readings arrive in a different order than they were collected.
/// </summary>
public static class NetworkChaos
{
    public static List<TelemetryReadingMessage> Apply(
        IReadOnlyList<TelemetryReadingMessage> readings,
        SimulatorOptions options,
        Random random)
    {
        var result = new List<TelemetryReadingMessage>(readings);

        if (random.NextDouble() < options.DuplicateReadingProbability)
        {
            var duplicate = result[random.Next(result.Count)];
            result.Insert(random.Next(result.Count + 1), duplicate);
        }

        if (result.Count > 1 && random.NextDouble() < options.ShuffleBatchProbability)
        {
            Shuffle(result, random);
        }

        return result;
    }

    private static void Shuffle<T>(List<T> list, Random random)
    {
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = random.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }
}
