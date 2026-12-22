using FrotaEmCampo.Api.Dtos;
using FrotaEmCampo.Domain.Rules;
using FrotaEmCampo.Infrastructure.Persistence.Repositories;

namespace FrotaEmCampo.Api.Services;

public class UtilizationQueryService : IUtilizationQueryService
{
    private readonly IMachineRepository _machineRepository;
    private readonly ITelemetryReadingRepository _readingRepository;
    private readonly UtilizationCalculator _calculator;

    public UtilizationQueryService(
        IMachineRepository machineRepository,
        ITelemetryReadingRepository readingRepository,
        UtilizationCalculator calculator)
    {
        _machineRepository = machineRepository;
        _readingRepository = readingRepository;
        _calculator = calculator;
    }

    public async Task<UtilizationDto?> GetAsync(Guid machineId, DateOnly date, CancellationToken cancellationToken = default)
    {
        var machine = await _machineRepository.GetByIdAsync(machineId, cancellationToken);
        if (machine is null)
            return null;

        var readings = await _readingRepository.GetByMachineAndDayAsync(machineId, date, cancellationToken);
        var result = _calculator.Calculate(date, readings, DateTime.UtcNow);

        return new UtilizationDto(
            machineId,
            result.Date,
            Math.Round(result.Operating.TotalHours, 2),
            Math.Round(result.Idle.TotalHours, 2),
            Math.Round(result.Off.TotalHours, 2));
    }
}
