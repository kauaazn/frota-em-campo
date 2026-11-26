using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace FrotaEmCampo.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "machines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_machines", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "fuel_alerts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MachineId = table.Column<Guid>(type: "uuid", nullable: false),
                    PreviousReadingId = table.Column<Guid>(type: "uuid", nullable: false),
                    CurrentReadingId = table.Column<Guid>(type: "uuid", nullable: false),
                    PreviousCollectedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CurrentCollectedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    PreviousFuelLevelPercent = table.Column<double>(type: "double precision", nullable: false),
                    CurrentFuelLevelPercent = table.Column<double>(type: "double precision", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_fuel_alerts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_fuel_alerts_machines_MachineId",
                        column: x => x.MachineId,
                        principalTable: "machines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "telemetry_readings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MachineId = table.Column<Guid>(type: "uuid", nullable: false),
                    CollectedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Latitude = table.Column<double>(type: "double precision", nullable: false),
                    Longitude = table.Column<double>(type: "double precision", nullable: false),
                    HourMeter = table.Column<double>(type: "double precision", nullable: false),
                    Rpm = table.Column<int>(type: "integer", nullable: false),
                    FuelLevelPercent = table.Column<double>(type: "double precision", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_telemetry_readings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_telemetry_readings_machines_MachineId",
                        column: x => x.MachineId,
                        principalTable: "machines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "machines",
                columns: new[] { "Id", "Name", "Type" },
                values: new object[,]
                {
                    { new Guid("11111111-0000-0000-0000-000000000001"), "Caminhão Fora-de-Estrada 01", "Truck" },
                    { new Guid("11111111-0000-0000-0000-000000000002"), "Caminhão Fora-de-Estrada 02", "Truck" },
                    { new Guid("22222222-0000-0000-0000-000000000001"), "Escavadeira Hidráulica 01", "Excavator" },
                    { new Guid("22222222-0000-0000-0000-000000000002"), "Escavadeira Hidráulica 02", "Excavator" },
                    { new Guid("33333333-0000-0000-0000-000000000001"), "Pá Carregadeira 01", "Loader" }
                });

            migrationBuilder.CreateIndex(
                name: "ix_fuel_alerts_machine_collected_at",
                table: "fuel_alerts",
                columns: new[] { "MachineId", "CurrentCollectedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "ix_telemetry_readings_machine_collected_at",
                table: "telemetry_readings",
                columns: new[] { "MachineId", "CollectedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "fuel_alerts");

            migrationBuilder.DropTable(
                name: "telemetry_readings");

            migrationBuilder.DropTable(
                name: "machines");
        }
    }
}
