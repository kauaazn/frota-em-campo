namespace FrotaEmCampo.Api.Dtos;

public record PagedResponseDto<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);
