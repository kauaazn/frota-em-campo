using FrotaEmCampo.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FrotaEmCampo.Infrastructure.Persistence;

public class FrotaDbContext : DbContext
{
    public FrotaDbContext(DbContextOptions<FrotaDbContext> options) : base(options)
    {
    }

    public DbSet<Machine> Machines => Set<Machine>();
    public DbSet<TelemetryReading> Readings => Set<TelemetryReading>();
    public DbSet<FuelAlert> FuelAlerts => Set<FuelAlert>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(FrotaDbContext).Assembly);
    }
}
