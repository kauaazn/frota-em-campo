using FrotaEmCampo.Domain.Entities;
using FrotaEmCampo.Domain.Enums;
using FrotaEmCampo.Domain.Rules;
using FrotaEmCampo.Infrastructure.Caching;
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
    public async Task ProcessAsync_ShuffledOfflineBatch_SortsByCollectionTimeAndDetectsFuelDrop()
    {
        var earlier = Message(BaseTime, rpm: 0, fuel: 85);
        var later = Message(BaseTime.AddMinutes(4), rpm: 0, fuel: 65);

        // Arrives reversed, mimicking NetworkChaos batch shuffling
        await _sut.ProcessAsync(new ReadingBatchMessage(_machineId, [later, earlier]));

        Assert.Single(_alerts.Alerts);
        Assert.Equal(20, _alerts.Alerts[0].DropPercentPoints);
        Assert.Equal(earlier.Id, _alerts.Alerts[0].PreviousReadingId);
        Assert.Equal(later.Id, _alerts.Alerts[0].CurrentReadingId);
    }

    [Fact]
    public async Task ProcessAsync_GradualFuelDrainAcrossMultipleStoppedTicks_RaisesAlert()
    {
        var batch = new ReadingBatchMessage(_machineId, [
            Message(BaseTime, rpm: 0, fuel: 80),
            Message(BaseTime.AddMinutes(1), rpm: 0, fuel: 74),
            Message(BaseTime.AddMinutes(2), rpm: 0, fuel: 68),
            Message(BaseTime.AddMinutes(3), rpm: 0, fuel: 62) // 18-point total drop in 3 min, all RPM=0
        ]);

        await _sut.ProcessAsync(batch);

        Assert.Single(_alerts.Alerts);
        Assert.Equal(18, _alerts.Alerts[0].DropPercentPoints);
    }

    [Fact]
    public async Task ProcessAsync_DropInterruptedByRunningEngine_DoesNotRaiseAlert()
    {
        var batch = new ReadingBatchMessage(_machineId, [
            Message(BaseTime, rpm: 0, fuel: 80),
            Message(BaseTime.AddMinutes(2), rpm: 1400, fuel: 70),
            Message(BaseTime.AddMinutes(4), rpm: 0, fuel: 60)
        ]);

        await _sut.ProcessAsync(batch);

        Assert.Empty(_alerts.Alerts);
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
    public async Task ProcessAsync_RetryAfterTransientRedisFailure_HealsCacheWithoutDuplicatingAlert()
    {
        var flakyCache = new FlakyOnceCache(_cache);
        var processor = new ReadingBatchProcessor(
            _readings,
            _alerts,
            flakyCache,
            new MachineStatusClassifier(idleRpmThreshold: 800),
            new FuelAnomalyDetector(dropThresholdPercentPoints: 15, window: TimeSpan.FromMinutes(10)),
            NullLogger<ReadingBatchProcessor>.Instance);

        var batch = new ReadingBatchMessage(_machineId, [
            Message(BaseTime, rpm: 0, fuel: 80),
            Message(BaseTime.AddMinutes(3), rpm: 0, fuel: 60)
        ]);

        await Assert.ThrowsAsync<InvalidOperationException>(() => processor.ProcessAsync(batch));
        Assert.Null(await _cache.GetAsync(_machineId));
        Assert.Single(_alerts.Alerts);

        // Retry same batch: readings are already in Postgres, yet cache is healed and alert is not duplicated
        await processor.ProcessAsync(batch);

        var state = await _cache.GetAsync(_machineId);
        Assert.NotNull(state);
        Assert.Equal(60, state!.FuelLevelPercent);
        Assert.Single(_alerts.Alerts);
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

    private sealed class FlakyOnceCache(IMachineStateCache inner) : IMachineStateCache
    {
        private bool _failed;

        public Task<MachineLastState?> GetAsync(Guid machineId, CancellationToken cancellationToken = default) =>
            inner.GetAsync(machineId, cancellationToken);

        public Task<IReadOnlyDictionary<Guid, MachineLastState>> GetAllAsync(IEnumerable<Guid> machineIds, CancellationToken cancellationToken = default) =>
            inner.GetAllAsync(machineIds, cancellationToken);

        public Task<bool> SetIfNewerAsync(MachineLastState state, CancellationToken cancellationToken = default)
        {
            if (!_failed)
            {
                _failed = true;
                throw new InvalidOperationException("Simulated Redis transient outage");
            }
            return inner.SetIfNewerAsync(state, cancellationToken);
        }
    }
}
