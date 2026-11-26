using FrotaEmCampo.Domain.Entities;
using FrotaEmCampo.Infrastructure.Messaging.Contracts;
using FrotaEmCampo.Simulator.Options;

namespace FrotaEmCampo.Simulator;

/// <summary>
/// Simulates a single machine: it keeps collecting readings on every tick regardless of
/// connectivity, but only readings taken while online get sent right away. Readings taken
/// while offline pile up in a local buffer and go out together, as one batch, the moment the
/// machine regains signal - which is exactly when real telemetry hardware behaves this way.
/// </summary>
public class MachineSimulator
{
    private readonly Machine _machine;
    private readonly SimulatorOptions _options;
    private readonly Random _random;

    private readonly List<TelemetryReadingMessage> _offlineBuffer = new();

    private bool _isOnline = true;
    private double _hourMeter;
    private double _fuelLevelPercent = 100;
    private double _latitude;
    private double _longitude;

    public MachineSimulator(Machine machine, SimulatorOptions options, Random random)
    {
        _machine = machine;
        _options = options;
        _random = random;

        _latitude = -20 + _random.NextDouble() * 10;
        _longitude = -50 + _random.NextDouble() * 10;
    }

    public Guid MachineId => _machine.Id;

    public string MachineName => _machine.Name;

    public bool IsOnline => _isOnline;

    /// <summary>
    /// Advances the simulation by one tick. Returns the batch of readings ready to publish
    /// now (a single reading when already online, the whole offline buffer plus the current
    /// reading right after reconnecting), or null when the machine is still offline.
    /// </summary>
    public IReadOnlyList<TelemetryReadingMessage>? Tick(DateTime nowUtc)
    {
        var wasOffline = !_isOnline;
        UpdateConnectivity();

        var reading = GenerateReading(nowUtc);

        if (!_isOnline)
        {
            _offlineBuffer.Add(reading);
            return null;
        }

        if (wasOffline && _offlineBuffer.Count > 0)
        {
            var flushed = new List<TelemetryReadingMessage>(_offlineBuffer) { reading };
            _offlineBuffer.Clear();
            return flushed;
        }

        return [reading];
    }

    private void UpdateConnectivity()
    {
        if (_isOnline && _random.NextDouble() < _options.GoOfflineProbability)
        {
            _isOnline = false;
        }
        else if (!_isOnline && _random.NextDouble() < _options.ComeOnlineProbability)
        {
            _isOnline = true;
        }
    }

    private TelemetryReadingMessage GenerateReading(DateTime collectedAtUtc)
    {
        var rpm = NextRpm();
        AdvanceHourMeter(rpm);
        AdvanceFuelLevel(rpm);
        Wander();

        return new TelemetryReadingMessage(
            Id: Guid.NewGuid(),
            MachineId: _machine.Id,
            CollectedAtUtc: collectedAtUtc,
            Latitude: _latitude,
            Longitude: _longitude,
            HourMeter: Math.Round(_hourMeter, 2),
            Rpm: rpm,
            FuelLevelPercent: Math.Round(_fuelLevelPercent, 2));
    }

    private int NextRpm()
    {
        var roll = _random.NextDouble();
        return roll switch
        {
            < 0.2 => 0, // Off
            < 0.45 => _random.Next(1, 801), // Idle
            _ => _random.Next(801, 2201) // Operating
        };
    }

    private void AdvanceHourMeter(int rpm)
    {
        if (rpm <= 0)
            return;

        _hourMeter += _options.TickIntervalSeconds / 3600.0;
    }

    private void AdvanceFuelLevel(int rpm)
    {
        if (rpm > 800)
            _fuelLevelPercent -= _random.NextDouble() * 0.6;
        else if (rpm > 0)
            _fuelLevelPercent -= _random.NextDouble() * 0.15;
        else if (_random.NextDouble() < _options.FuelTheftInjectionProbability)
            _fuelLevelPercent -= 15 + _random.NextDouble() * 15; // theft/leak scenario, on purpose

        if (_fuelLevelPercent <= 10)
            _fuelLevelPercent = 95 + _random.NextDouble() * 5; // refuel

        _fuelLevelPercent = Math.Clamp(_fuelLevelPercent, 0, 100);
    }

    private void Wander()
    {
        _latitude += (_random.NextDouble() - 0.5) * 0.001;
        _longitude += (_random.NextDouble() - 0.5) * 0.001;
    }
}
