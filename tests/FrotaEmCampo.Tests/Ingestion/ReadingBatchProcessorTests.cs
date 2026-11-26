using FrotaEmCampo.Domain.Enums;
using FrotaEmCampo.Domain.Rules;
using FrotaEmCampo.Infrastructure.Messaging.Contracts;
using FrotaEmCampo.Ingestion.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace FrotaEmCampo.Tests.Ingestion;

public class ReadingBatchProcessorTests
{
    private readonly FakeTelemetryReadingRepository _readings = new();
    private readonly FakeFuelAlertRepository _alerts = new();
    private readonly FakeMachineStateCache _cache = new();
    private readonly ReadingBatchProcessor _sut;
    private readonly Guid _machineId = Guid.NewGuid();
    private static readonly DateTime BaseTime = new(2026, 1, 1, 8, 0, 0, DateTimeKind.Utc);

    public ReadingBatchProcessorTests()
    {
        _sut = new ReadingBatchProcessor(
            _readings,
            _alerts,
            _cache,
            new MachineStatusClassifier(idleRpmThreshold: 800),
            new FuelAnomalyDetector(dropThresholdPercentPoints: 15, window: TimeSpan.FromMinutes(10)),
            NullLogger<ReadingBatchProcessor>.Instance);
    }

    private TelemetryReadingMessage Message(DateTime collectedAt, int rpm, double fuel) =>
        new(Guid.NewGuid(), _machineId, collectedAt, -20.1, -43.9, 100, rpm, fuel);

    [Fact]
    public async Task ProcessAsync_SharpFuelDropWhileStopped_RaisesAlert()
    {
        var first = Message(BaseTime, rpm: 0, fuel: 80);
        var second = Message(BaseTime.AddMinutes(5), rpm: 0, fuel: 60);

        await _sut.ProcessAsync(new ReadingBatchMessage(_machineId, [first]));
        await _sut.ProcessAsync(new ReadingBatchMessage(_machineId, [second]));

        Assert.Single(_alerts.Alerts);
        Assert.Equal(20, _alerts.Alerts[0].DropPercentPoints);
    }

    [Fact]
    public async Task ProcessAsync_NormalConsumptionWhileOperating_DoesNotRaiseAlert()
    {
        var first = Message(BaseTime, rpm: 1500, fuel: 80);
        var second = Message(BaseTime.AddMinutes(5), rpm: 1500, fuel: 60);

        await _sut.ProcessAsync(new ReadingBatchMessage(_machineId, [first]));
        await _sut.ProcessAsync(new ReadingBatchMessage(_machineId, [second]));

        Assert.Empty(_alerts.Alerts);
    }

    [Fact]
    public async Task ProcessAsync_DuplicateReading_IsNotReAppliedToState()
    {
        var reading = Message(BaseTime, rpm: 1500, fuel: 80);

        await _sut.ProcessAsync(new ReadingBatchMessage(_machineId, [reading]));
        await _sut.ProcessAsync(new ReadingBatchMessage(_machineId, [reading]));

        var state = await _cache.GetAsync(_machineId);
        Assert.NotNull(state);
        Assert.Equal(80, state!.FuelLevelPercent);
    }

    [Fact]
    public async Task ProcessAsync_ReadingOlderThanCachedState_DoesNotOverwriteCache()
    {
        var newer = Message(BaseTime.AddMinutes(10), rpm: 1500, fuel: 70);
        var late = Message(BaseTime, rpm: 0, fuel: 90);

        await _sut.ProcessAsync(new ReadingBatchMessage(_machineId, [newer]));
        await _sut.ProcessAsync(new ReadingBatchMessage(_machineId, [late]));

        var state = await _cache.GetAsync(_machineId);
        Assert.Equal(MachineStatus.Operating, state!.Status);
        Assert.Equal(70, state.FuelLevelPercent);
    }

    [Fact]
    public async Task ProcessAsync_ReadingUpdatesCacheWithClassifiedStatus()
    {
        var reading = Message(BaseTime, rpm: 400, fuel: 50);

        await _sut.ProcessAsync(new ReadingBatchMessage(_machineId, [reading]));

        var state = await _cache.GetAsync(_machineId);
        Assert.Equal(MachineStatus.Idle, state!.Status);
    }
}
