using FrotaEmCampo.Domain.Entities;
using FrotaEmCampo.Domain.Rules;

namespace FrotaEmCampo.Tests.Domain;

public class FuelAnomalyDetectorTests
{
    private readonly FuelAnomalyDetector _sut = new();
    private readonly Guid _machineId = Guid.NewGuid();
    private static readonly DateTime BaseTime = new(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);

    private TelemetryReading Reading(DateTime time, int rpm, double fuel) =>
        TelemetryReading.Create(Guid.NewGuid(), _machineId, time, 0, 0, 100, rpm, fuel);

    [Fact]
    public void IsAnomalous_BigDropWhileStoppedWithinWindow_ReturnsTrue()
    {
        var previous = Reading(BaseTime, rpm: 0, fuel: 80);
        var current = Reading(BaseTime.AddMinutes(5), rpm: 0, fuel: 60);

        Assert.True(_sut.IsAnomalous(previous, current));
    }

    [Fact]
    public void IsAnomalous_DropExactlyAtThreshold_ReturnsFalse()
    {
        var previous = Reading(BaseTime, rpm: 0, fuel: 80);
        var current = Reading(BaseTime.AddMinutes(5), rpm: 0, fuel: 65);

        Assert.False(_sut.IsAnomalous(previous, current));
    }

    [Fact]
    public void IsAnomalous_BigDropButOutsideWindow_ReturnsFalse()
    {
        var previous = Reading(BaseTime, rpm: 0, fuel: 80);
        var current = Reading(BaseTime.AddMinutes(11), rpm: 0, fuel: 60);

        Assert.False(_sut.IsAnomalous(previous, current));
    }

    [Fact]
    public void IsAnomalous_MachineOperating_ReturnsFalse()
    {
        var previous = Reading(BaseTime, rpm: 1200, fuel: 80);
        var current = Reading(BaseTime.AddMinutes(5), rpm: 1200, fuel: 60);

        Assert.False(_sut.IsAnomalous(previous, current));
    }

    [Fact]
    public void IsAnomalous_OnlyCurrentStopped_ReturnsFalse()
    {
        var previous = Reading(BaseTime, rpm: 1200, fuel: 80);
        var current = Reading(BaseTime.AddMinutes(5), rpm: 0, fuel: 60);

        Assert.False(_sut.IsAnomalous(previous, current));
    }

    [Fact]
    public void IsAnomalous_SmallDropWhileStopped_ReturnsFalse()
    {
        var previous = Reading(BaseTime, rpm: 0, fuel: 80);
        var current = Reading(BaseTime.AddMinutes(5), rpm: 0, fuel: 75);

        Assert.False(_sut.IsAnomalous(previous, current));
    }

    [Fact]
    public void IsAnomalous_ReadingsOutOfOrder_ReturnsFalse()
    {
        var previous = Reading(BaseTime, rpm: 0, fuel: 60);
        var current = Reading(BaseTime.AddMinutes(-5), rpm: 0, fuel: 80);

        Assert.False(_sut.IsAnomalous(previous, current));
    }

    [Fact]
    public void IsAnomalous_CustomThresholdAndWindow_RespectsConfiguration()
    {
        var sut = new FuelAnomalyDetector(dropThresholdPercentPoints: 5, window: TimeSpan.FromMinutes(30));
        var previous = Reading(BaseTime, rpm: 0, fuel: 50);
        var current = Reading(BaseTime.AddMinutes(20), rpm: 0, fuel: 44);

        Assert.True(sut.IsAnomalous(previous, current));
    }
}
