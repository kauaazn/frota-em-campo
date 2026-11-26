using FrotaEmCampo.Domain.Enums;

namespace FrotaEmCampo.Domain.Rules;

/// <summary>
/// Derives a machine's operating status from its engine RPM. Below the idle threshold
/// but still running is "Idle" (engine on, machine not working); zero RPM is "Off".
/// </summary>
public class MachineStatusClassifier
{
    public const int DefaultIdleRpmThreshold = 800;

    private readonly int _idleRpmThreshold;

    public MachineStatusClassifier(int idleRpmThreshold = DefaultIdleRpmThreshold)
    {
        if (idleRpmThreshold < 0)
            throw new ArgumentOutOfRangeException(nameof(idleRpmThreshold), "Idle RPM threshold cannot be negative.");

        _idleRpmThreshold = idleRpmThreshold;
    }

    public MachineStatus Classify(int rpm)
    {
        if (rpm <= 0)
            return MachineStatus.Off;

        return rpm <= _idleRpmThreshold ? MachineStatus.Idle : MachineStatus.Operating;
    }
}
