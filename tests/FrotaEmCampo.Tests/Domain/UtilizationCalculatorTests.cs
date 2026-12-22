using FrotaEmCampo.Domain.Entities;
using FrotaEmCampo.Domain.Rules;

namespace FrotaEmCampo.Tests.Domain;

public class UtilizationCalculatorTests
{
    private readonly UtilizationCalculator _sut = new(new MachineStatusClassifier(idleRpmThreshold: 800));
    private readonly Guid _machineId = Guid.NewGuid();
    private static readonly DateOnly Date = new(2026, 1, 1);
    private static readonly DateTime DayStart = Date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

    private TelemetryReading Reading(TimeSpan offset, int rpm) =>
        TelemetryReading.Create(Guid.NewGuid(), _machineId, DayStart + offset, 0, 0, 0, rpm, 100);

    [Fact]
    public void Calculate_NoReadings_CountsWholeDayAsOff()
    {
        var result = _sut.Calculate(Date, []);

        Assert.Equal(TimeSpan.Zero, result.Operating);
        Assert.Equal(TimeSpan.Zero, result.Idle);
        Assert.Equal(TimeSpan.FromHours(24), result.Off);
    }

    [Fact]
    public void Calculate_GapBeforeFirstReading_CountsGapAsOff()
    {
        var readings = new[] { Reading(TimeSpan.FromHours(6), rpm: 1500) };

        var result = _sut.Calculate(Date, readings);

        Assert.Equal(TimeSpan.FromHours(18), result.Operating);
        Assert.Equal(TimeSpan.FromHours(6), result.Off);
    }

    [Fact]
    public void Calculate_StatusHoldsUntilNextReading()
    {
        var readings = new[]
        {
            Reading(TimeSpan.Zero, rpm: 1500),       // Operating 00:00-08:00
            Reading(TimeSpan.FromHours(8), rpm: 400), // Idle 08:00-16:00
            Reading(TimeSpan.FromHours(16), rpm: 0)   // Off 16:00-24:00
        };

        var result = _sut.Calculate(Date, readings);

        Assert.Equal(TimeSpan.FromHours(8), result.Operating);
        Assert.Equal(TimeSpan.FromHours(8), result.Idle);
        Assert.Equal(TimeSpan.FromHours(8), result.Off);
    }

    [Fact]
    public void Calculate_ReadingsOutOfOrderInInput_AreSortedBeforeCalculating()
    {
        var operating = Reading(TimeSpan.FromHours(12), rpm: 1500);
        var initial = Reading(TimeSpan.Zero, rpm: 0);
        var readings = new[] { operating, initial };

        var result = _sut.Calculate(Date, readings);

        Assert.Equal(TimeSpan.FromHours(12), result.Operating);
        Assert.Equal(TimeSpan.FromHours(12), result.Off);
    }

    [Fact]
    public void Calculate_ReadingsOutsideDayRange_AreIgnored()
    {
        var readings = new[]
        {
            Reading(TimeSpan.FromHours(-1), rpm: 1500),
            Reading(TimeSpan.FromHours(1), rpm: 1500),
            Reading(TimeSpan.FromHours(25), rpm: 1500)
        };

        var result = _sut.Calculate(Date, readings);

        Assert.Equal(TimeSpan.FromHours(23), result.Operating);
        Assert.Equal(TimeSpan.FromHours(1), result.Off);
    }

    [Fact]
    public void Calculate_InProgressDayWithAsOfUtc_DoesNotCountFutureHoursAsOperating()
    {
        var readings = new[] { Reading(TimeSpan.FromHours(8), rpm: 1500) };

        var result = _sut.Calculate(Date, readings, asOfUtc: DayStart.AddHours(10));

        Assert.Equal(TimeSpan.FromHours(2), result.Operating);
        Assert.Equal(TimeSpan.FromHours(22), result.Off);
    }
}
