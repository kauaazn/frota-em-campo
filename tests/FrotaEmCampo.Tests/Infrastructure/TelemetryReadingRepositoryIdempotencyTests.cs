using FrotaEmCampo.Domain.Entities;
using FrotaEmCampo.Infrastructure.Persistence.Repositories;
using Microsoft.Extensions.Logging.Abstractions;

namespace FrotaEmCampo.Tests.Infrastructure;

/// <summary>
/// Exercises the real idempotency path against a real Postgres: a reading id already
/// persisted must be rejected by the unique index, with no SELECT before the insert.
/// </summary>
public class TelemetryReadingRepositoryIdempotencyTests : IClassFixture<PostgresFixture>
{
    private readonly PostgresFixture _fixture;

    public TelemetryReadingRepositoryIdempotencyTests(PostgresFixture fixture)
    {
        _fixture = fixture;
    }

    [DockerFact]
    public async Task TryInsertAsync_DuplicateId_IsIgnoredAndOriginalRowUntouched()
    {
        var machineId = FrotaEmCampo.Domain.SeedMachines.All[0].Id;
        var readingId = Guid.NewGuid();
        var collectedAt = new DateTime(2026, 1, 1, 8, 0, 0, DateTimeKind.Utc);

        await using var dbContext = _fixture.CreateDbContext();
        var repository = new TelemetryReadingRepository(dbContext, NullLogger<TelemetryReadingRepository>.Instance);

        var original = TelemetryReading.Create(readingId, machineId, collectedAt, -20.1, -43.9, 100, 1200, 80);
        var duplicate = TelemetryReading.Create(readingId, machineId, collectedAt, -20.1, -43.9, 100, 1200, 1);

        var firstInsert = await repository.TryInsertAsync(original);
        var secondInsert = await repository.TryInsertAsync(duplicate);

        Assert.True(firstInsert);
        Assert.False(secondInsert);

        await using var verifyContext = _fixture.CreateDbContext();
        var stored = await verifyContext.Readings.FindAsync(readingId);
        Assert.NotNull(stored);
        Assert.Equal(80, stored!.FuelLevelPercent);
    }

    [DockerFact]
    public async Task TryInsertAsync_DifferentIds_BothPersisted()
    {
        var machineId = FrotaEmCampo.Domain.SeedMachines.All[0].Id;
        var collectedAt = new DateTime(2026, 1, 1, 9, 0, 0, DateTimeKind.Utc);

        await using var dbContext = _fixture.CreateDbContext();
        var repository = new TelemetryReadingRepository(dbContext, NullLogger<TelemetryReadingRepository>.Instance);

        var first = TelemetryReading.Create(Guid.NewGuid(), machineId, collectedAt, 0, 0, 100, 1200, 80);
        var second = TelemetryReading.Create(Guid.NewGuid(), machineId, collectedAt.AddMinutes(1), 0, 0, 101, 1200, 79);

        Assert.True(await repository.TryInsertAsync(first));
        Assert.True(await repository.TryInsertAsync(second));
    }
}
