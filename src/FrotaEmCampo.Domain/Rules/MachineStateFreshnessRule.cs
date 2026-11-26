namespace FrotaEmCampo.Domain.Rules;

/// <summary>
/// Readings can arrive late and out of order. The cached "last known state" of a machine
/// must only move forward in collection time, never backward.
/// </summary>
public static class MachineStateFreshnessRule
{
    public static bool ShouldUpdate(DateTime? currentStateCollectedAtUtc, DateTime newReadingCollectedAtUtc)
    {
        return currentStateCollectedAtUtc is null || newReadingCollectedAtUtc > currentStateCollectedAtUtc.Value;
    }
}
