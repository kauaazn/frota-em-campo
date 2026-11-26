namespace FrotaEmCampo.Infrastructure.Persistence.Repositories;

public record PagedResult<T>(IReadOnlyList<T> Items, int TotalCount, int Page, int PageSize);
