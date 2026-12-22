using FrotaEmCampo.Domain.Entities;
using FrotaEmCampo.Domain.Enums;

namespace FrotaEmCampo.Domain.Rules;

/// <summary>
/// Computes how many hours a machine spent Operating, Idle and Off during a given day,
/// from its readings ordered by collection time. Each reading's status holds until the next
/// reading (or up to the effective end of the day / <c>asOfUtc</c> for an in-progress day).
/// Periods before the first reading of the day, or after <c>asOfUtc</c>, are counted as Off.
/// </summary>
public class UtilizationCalculator
{
    private readonly MachineStatusClassifier _classifier;

    public UtilizationCalculator(MachineStatusClassifier classifier)
    {
        _classifier = classifier;
    }

    public UtilizationResult Calculate(
        DateOnly date,
        IReadOnlyList<TelemetryReading> readingsForDay,
        DateTime? asOfUtc = null)
    {
        var dayStart = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var dayEnd = dayStart.AddDays(1);
        var effectiveEnd = asOfUtc is not null && asOfUtc.Value < dayEnd
            ? (asOfUtc.Value < dayStart ? dayStart : asOfUtc.Value)
            : dayEnd;

        var ordered = readingsForDay
            .Where(r => r.CollectedAtUtc >= dayStart && r.CollectedAtUtc < effectiveEnd)
            .OrderBy(r => r.CollectedAtUtc)
            .ToList();

        var totals = new Dictionary<MachineStatus, TimeSpan>
        {
            [MachineStatus.Operating] = TimeSpan.Zero,
            [MachineStatus.Idle] = TimeSpan.Zero,
            [MachineStatus.Off] = TimeSpan.Zero
        };

        if (ordered.Count == 0)
        {
            totals[MachineStatus.Off] = dayEnd - dayStart;
            return ToResult(date, totals);
        }

        var cursor = dayStart;
        if (ordered[0].CollectedAtUtc > cursor)
        {
            totals[MachineStatus.Off] += ordered[0].CollectedAtUtc - cursor;
            cursor = ordered[0].CollectedAtUtc;
        }

        for (var i = 0; i < ordered.Count; i++)
        {
            var intervalEnd = i + 1 < ordered.Count ? ordered[i + 1].CollectedAtUtc : effectiveEnd;
            var status = _classifier.Classify(ordered[i].Rpm);
            totals[status] += intervalEnd - cursor;
            cursor = intervalEnd;
        }

        if (effectiveEnd < dayEnd)
        {
            totals[MachineStatus.Off] += dayEnd - effectiveEnd;
        }

        return ToResult(date, totals);
    }

    private static UtilizationResult ToResult(DateOnly date, Dictionary<MachineStatus, TimeSpan> totals) =>
        new(date, totals[MachineStatus.Operating], totals[MachineStatus.Idle], totals[MachineStatus.Off]);
}
