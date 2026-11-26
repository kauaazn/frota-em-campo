using FrotaEmCampo.Api.Services;

namespace FrotaEmCampo.Api.Endpoints;

public static class MachinesEndpoints
{
    public static IEndpointRouteBuilder MapMachinesEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/machines").WithTags("Machines");

        group.MapGet("/", async (IMachinesQueryService service, CancellationToken cancellationToken) =>
        {
            var machines = await service.GetAllAsync(cancellationToken);
            return Results.Ok(machines);
        })
        .WithName("GetMachines")
        .WithSummary("Lists every machine with its last known state.")
        .Produces<IReadOnlyList<Dtos.MachineDto>>();

        group.MapGet("/{id:guid}", async (Guid id, IMachinesQueryService service, CancellationToken cancellationToken) =>
        {
            var machine = await service.GetByIdAsync(id, cancellationToken);
            return machine is null
                ? Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Machine not found", detail: $"No machine with id '{id}'.")
                : Results.Ok(machine);
        })
        .WithName("GetMachineById")
        .WithSummary("Gets a single machine with its last known state.")
        .Produces<Dtos.MachineDto>()
        .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/{id:guid}/readings", async (
            Guid id,
            DateTime? from,
            DateTime? to,
            int page,
            int pageSize,
            IReadingsQueryService service,
            CancellationToken cancellationToken) =>
        {
            page = page <= 0 ? 1 : page;
            pageSize = pageSize <= 0 ? 50 : pageSize;

            var errors = new Dictionary<string, string[]>();
            if (pageSize > 500)
                errors["pageSize"] = ["pageSize must not exceed 500."];
            if (from is not null && to is not null && from > to)
                errors["from"] = ["'from' must not be later than 'to'."];

            if (errors.Count > 0)
                return Results.ValidationProblem(errors);

            var result = await service.GetPagedAsync(id, from, to, page, pageSize, cancellationToken);
            return result is null
                ? Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Machine not found", detail: $"No machine with id '{id}'.")
                : Results.Ok(result);
        })
        .WithName("GetMachineReadings")
        .WithSummary("Lists a machine's readings in a time range, paginated.")
        .Produces<Dtos.PagedResponseDto<Dtos.ReadingDto>>()
        .ProducesValidationProblem()
        .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/{id:guid}/utilization", async (
            Guid id,
            DateOnly? date,
            IUtilizationQueryService service,
            CancellationToken cancellationToken) =>
        {
            if (date is null)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["date"] = ["The 'date' query parameter is required (format: yyyy-MM-dd)."]
                });
            }

            var result = await service.GetAsync(id, date.Value, cancellationToken);
            return result is null
                ? Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Machine not found", detail: $"No machine with id '{id}'.")
                : Results.Ok(result);
        })
        .WithName("GetMachineUtilization")
        .WithSummary("Gets how many hours a machine spent operating, idle and off on a given day.")
        .Produces<Dtos.UtilizationDto>()
        .ProducesValidationProblem()
        .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }
}
