using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FrotaEmCampo.Infrastructure.Persistence;

/// <summary>
/// Lets `dotnet ef` create migrations without a running host (the Ingestion/Api projects wire
/// up the real connection string through DI at runtime). Only used by the design-time tooling.
/// </summary>
public class FrotaDbContextFactory : IDesignTimeDbContextFactory<FrotaDbContext>
{
    public FrotaDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<FrotaDbContext>();
        optionsBuilder.UseNpgsql("Host=localhost;Port=5432;Database=frota;Username=frota;Password=frota");
        return new FrotaDbContext(optionsBuilder.Options);
    }
}
