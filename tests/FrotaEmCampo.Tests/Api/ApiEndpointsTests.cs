using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FrotaEmCampo.Api.Dtos;
using FrotaEmCampo.Domain;
using FrotaEmCampo.Domain.Entities;
using FrotaEmCampo.Domain.Enums;
using FrotaEmCampo.Infrastructure.Caching;
using FrotaEmCampo.Infrastructure.Persistence.Repositories;
using FrotaEmCampo.Tests.Ingestion;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FrotaEmCampo.Tests.Api;

public class ApiEndpointsTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private static (WebApplicationFactory<Program> Factory, FakeTelemetryReadingRepository Readings, FakeFuelAlertRepository Alerts, FakeMachineStateCache Cache)
        CreateFactory()
    {
        var readings = new FakeTelemetryReadingRepository();
        var alerts = new FakeFuelAlertRepository();
        var cache = new FakeMachineStateCache();
        var machines = new FakeMachineRepository(SeedMachines.All);

        var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IMachineRepository>();
                services.RemoveAll<ITelemetryReadingRepository>();
                services.RemoveAll<IFuelAlertRepository>();
                services.RemoveAll<IMachineStateCache>();

                services.AddSingleton<IMachineRepository>(machines);
                services.AddSingleton<ITelemetryReadingRepository>(readings);
                services.AddSingleton<IFuelAlertRepository>(alerts);
                services.AddSingleton<IMachineStateCache>(cache);
            });
        });

        return (factory, readings, alerts, cache);
    }

    [Fact]
    public async Task GetMachines_FallsBackToPostgresWhenCacheIsEmptyAndRepopulatesCache()
    {
        var (factory, readings, _, cache) = CreateFactory();
        await using var _ = factory;
        var machine = SeedMachines.All[0];
        var collectedAt = new DateTime(2026, 2, 1, 12, 0, 0, DateTimeKind.Utc);
        await readings.TryInsertAsync(TelemetryReading.Create(Guid.NewGuid(), machine.Id, collectedAt, -20.0, -43.9, 500, 1500, 77));

        using var client = factory.CreateClient();
        var response = await client.GetAsync("/machines");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var list = await response.Content.ReadFromJsonAsync<List<MachineDto>>(JsonOptions);
        Assert.NotNull(list);
        var first = list!.Single(m => m.Id == machine.Id);
        Assert.NotNull(first.LastState);
        Assert.Equal(MachineStatus.Operating, first.LastState!.Status);
        Assert.Equal(77, first.LastState.FuelLevelPercent);
        Assert.NotNull(await cache.GetAsync(machine.Id));
    }

    [Fact]
    public async Task GetMachineById_UnknownId_Returns404ProblemDetails()
    {
        var (factory, _, _, _) = CreateFactory();
        await using var _ = factory;
        using var client = factory.CreateClient();

        var response = await client.GetAsync($"/machines/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetMachineReadings_OmittingPageParamsAndUsingTimezoneOffset_Succeeds()
    {
        var (factory, readings, _, _) = CreateFactory();
        await using var _ = factory;
        var machine = SeedMachines.All[0];
        await readings.TryInsertAsync(TelemetryReading.Create(
            Guid.NewGuid(),
            machine.Id,
            new DateTime(2026, 2, 1, 15, 0, 0, DateTimeKind.Utc),
            -20.0, -43.9, 500, 1400, 80));

        using var client = factory.CreateClient();
        // Omit page & pageSize and pass local offset (-03:00) — previously failed with 400 / 500.
        var response = await client.GetAsync(
            $"/machines/{machine.Id}/readings?from=2026-02-01T11:00:00-03:00&to=2026-02-01T13:00:00-03:00");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var paged = await response.Content.ReadFromJsonAsync<PagedResponseDto<ReadingDto>>(JsonOptions);
        Assert.NotNull(paged);
        Assert.Equal(1, paged!.TotalCount);
        Assert.Equal(1, paged.Page);
        Assert.Equal(50, paged.PageSize);
    }

    [Fact]
    public async Task GetMachineReadings_InvalidPageSize_Returns400ValidationProblem()
    {
        var (factory, _, _, _) = CreateFactory();
        await using var _ = factory;
        using var client = factory.CreateClient();

        var response = await client.GetAsync($"/machines/{SeedMachines.All[0].Id}/readings?pageSize=999");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetMachineUtilization_MissingDate_Returns400()
    {
        var (factory, _, _, _) = CreateFactory();
        await using var _ = factory;
        using var client = factory.CreateClient();

        var response = await client.GetAsync($"/machines/{SeedMachines.All[0].Id}/utilization");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetAlerts_ReturnsPaginatedAlerts()
    {
        var (factory, _, alerts, _) = CreateFactory();
        await using var _ = factory;
        var machine = SeedMachines.All[0];
        var prev = TelemetryReading.Create(Guid.NewGuid(), machine.Id, new DateTime(2026, 2, 1, 10, 0, 0, DateTimeKind.Utc), 0, 0, 100, 0, 80);
        var curr = TelemetryReading.Create(Guid.NewGuid(), machine.Id, new DateTime(2026, 2, 1, 10, 5, 0, DateTimeKind.Utc), 0, 0, 100, 0, 60);
        await alerts.AddAsync(FuelAlert.Create(machine.Id, prev, curr, DateTime.UtcNow));

        using var client = factory.CreateClient();
        var response = await client.GetAsync("/alerts");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var paged = await response.Content.ReadFromJsonAsync<PagedResponseDto<AlertDto>>(JsonOptions);
        Assert.NotNull(paged);
        Assert.Equal(1, paged!.TotalCount);
        Assert.Single(paged.Items);
    }

    private sealed class FakeMachineRepository(IReadOnlyList<Machine> machines) : IMachineRepository
    {
        public Task<IReadOnlyList<Machine>> GetAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(machines);

        public Task<Machine?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(machines.FirstOrDefault(m => m.Id == id));
    }
}
