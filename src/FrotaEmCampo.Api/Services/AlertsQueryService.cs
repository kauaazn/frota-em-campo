using FrotaEmCampo.Api.Dtos;
using FrotaEmCampo.Domain.Entities;
using FrotaEmCampo.Infrastructure.Persistence.Repositories;

namespace FrotaEmCampo.Api.Services;

public class AlertsQueryService : IAlertsQueryService
{
    private readonly IFuelAlertRepository _fuelAlertRepository;

    public AlertsQueryService(IFuelAlertRepository fuelAlertRepository)
    {
        _fuelAlertRepository = fuelAlertRepository;
    }

    public async Task<PagedResponseDto<AlertDto>> GetPagedAsync(
        Guid? machineId,
        DateTime? fromUtc,
        DateTime? toUtc,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var paged = await _fuelAlertRepository.GetPagedAsync(machineId, fromUtc, toUtc, page, pageSize, cancellationToken);
        return new PagedResponseDto<AlertDto>(
            paged.Items.Select(ToDto).ToList(),
            paged.Page,
            paged.PageSize,
            paged.TotalCount);
    }

    private static AlertDto ToDto(FuelAlert alert) => new(
        alert.Id,
        alert.MachineId,
        alert.PreviousCollectedAtUtc,
        alert.CurrentCollectedAtUtc,
        alert.PreviousFuelLevelPercent,
        alert.CurrentFuelLevelPercent,
        alert.DropPercentPoints,
        alert.CreatedAtUtc);
}
