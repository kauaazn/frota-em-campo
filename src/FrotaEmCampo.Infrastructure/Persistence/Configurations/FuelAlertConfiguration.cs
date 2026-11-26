using FrotaEmCampo.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FrotaEmCampo.Infrastructure.Persistence.Configurations;

public class FuelAlertConfiguration : IEntityTypeConfiguration<FuelAlert>
{
    public void Configure(EntityTypeBuilder<FuelAlert> builder)
    {
        builder.ToTable("fuel_alerts");

        builder.HasKey(a => a.Id);

        builder.HasOne<Machine>()
            .WithMany()
            .HasForeignKey(a => a.MachineId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(a => new { a.MachineId, a.CurrentCollectedAtUtc })
            .HasDatabaseName("ix_fuel_alerts_machine_collected_at");

        builder.Ignore(a => a.DropPercentPoints);
    }
}
