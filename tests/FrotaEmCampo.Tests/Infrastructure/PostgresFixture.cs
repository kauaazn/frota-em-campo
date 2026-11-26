using Microsoft.EntityFrameworkCore;
using FrotaEmCampo.Infrastructure.Persistence;
using Testcontainers.PostgreSql;

namespace FrotaEmCampo.Tests.Infrastructure;

public sealed class PostgresFixture : IAsyncLifetime
{
    private PostgreSqlContainer? _container;

    public async Task InitializeAsync()
    {
        if (!DockerAvailability.IsAvailable)
            return;

        _container = new PostgreSqlBuilder("postgres:17-alpine").Build();
        await _container.StartAsync();

        await using var dbContext = CreateDbContext();
        await dbContext.Database.MigrateAsync();
    }

    public FrotaDbContext CreateDbContext()
    {
        var optionsBuilder = new DbContextOptionsBuilder<FrotaDbContext>();
        optionsBuilder.UseNpgsql(_container!.GetConnectionString());
        return new FrotaDbContext(optionsBuilder.Options);
    }

    public async Task DisposeAsync()
    {
        if (_container is not null)
            await _container.DisposeAsync();
    }
}
