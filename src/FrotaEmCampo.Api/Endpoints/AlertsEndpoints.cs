using FrotaEmCampo.Api.Services;

namespace FrotaEmCampo.Api.Endpoints;

public static class AlertsEndpoints
{
    public static IEndpointRouteBuilder MapAlertsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/alerts", async (
            Guid? machineId,
            DateTimeOffset? from,
            DateTimeOffset? to,
            int? page,
            int? pageSize,
            IAlertsQueryService service,
            CancellationToken cancellationToken) =>
        {
            var currentPage = page is null or <= 0 ? 1 : page.Value;
            var currentPageSize = pageSize is null or <= 0 ? 50 : pageSize.Value;
            var fromUtc = from?.UtcDateTime;
            var toUtc = to?.UtcDateTime;

            var errors = new Dictionary<string, string[]>();
            if (currentPageSize > 500)
                errors["pageSize"] = ["pageSize must not exceed 500."];
            if (fromUtc is not null && toUtc is not null && fromUtc > toUtc)
                errors["from"] = ["'from' must not be later than 'to'."];

            if (errors.Count > 0)
                return Results.ValidationProblem(errors);

            var alerts = await service.GetPagedAsync(machineId, fromUtc, toUtc, currentPage, currentPageSize, cancellationToken);
            return Results.Ok(alerts);
        })
        .WithName("GetAlerts")
        .WithTags("Alerts")
        .WithSummary("Lists fuel-theft/leak alerts, paginated and optionally filtered by machine and time range.")
        .Produces<Dtos.PagedResponseDto<Dtos.AlertDto>>()
        .ProducesValidationProblem();

        return app;
    }
}
