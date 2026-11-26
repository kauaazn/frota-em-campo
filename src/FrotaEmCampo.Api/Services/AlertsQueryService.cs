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

    public async Task<IReadOnlyList<AlertDto>> GetAsync(
        Guid? machineId,
        DateTime? fromUtc,
        DateTime? toUtc,
        CancellationToken cancellationToken = default)
    {
        var alerts = await _fuelAlertRepository.GetAsync(machineId, fromUtc, toUtc, cancellationToken);
        return alerts.Select(ToDto).ToList();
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
