using FrotaEmCampo.Api.Services;

namespace FrotaEmCampo.Api.Endpoints;

public static class AlertsEndpoints
{
    public static IEndpointRouteBuilder MapAlertsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/alerts", async (
            Guid? machineId,
            DateTime? from,
            DateTime? to,
            IAlertsQueryService service,
            CancellationToken cancellationToken) =>
        {
            if (from is not null && to is not null && from > to)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["from"] = ["'from' must not be later than 'to'."]
                });
            }

            var alerts = await service.GetAsync(machineId, from, to, cancellationToken);
            return Results.Ok(alerts);
        })
        .WithName("GetAlerts")
        .WithTags("Alerts")
        .WithSummary("Lists fuel-theft/leak alerts, optionally filtered by machine and time range.")
        .Produces<IReadOnlyList<Dtos.AlertDto>>()
        .ProducesValidationProblem();

        return app;
    }
}
