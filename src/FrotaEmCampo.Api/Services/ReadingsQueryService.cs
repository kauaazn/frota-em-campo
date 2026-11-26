using FrotaEmCampo.Api.Dtos;
using FrotaEmCampo.Domain.Entities;
using FrotaEmCampo.Infrastructure.Persistence.Repositories;

namespace FrotaEmCampo.Api.Services;

public class ReadingsQueryService : IReadingsQueryService
{
    private readonly IMachineRepository _machineRepository;
    private readonly ITelemetryReadingRepository _readingRepository;

    public ReadingsQueryService(IMachineRepository machineRepository, ITelemetryReadingRepository readingRepository)
    {
        _machineRepository = machineRepository;
        _readingRepository = readingRepository;
    }

    public async Task<PagedResponseDto<ReadingDto>?> GetPagedAsync(
        Guid machineId,
        DateTime? fromUtc,
        DateTime? toUtc,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var machine = await _machineRepository.GetByIdAsync(machineId, cancellationToken);
        if (machine is null)
            return null;

        var result = await _readingRepository.GetByMachineAndRangeAsync(machineId, fromUtc, toUtc, page, pageSize, cancellationToken);

        return new PagedResponseDto<ReadingDto>(
            result.Items.Select(ToDto).ToList(),
            result.Page,
            result.PageSize,
            result.TotalCount);
    }

    private static ReadingDto ToDto(TelemetryReading reading) => new(
        reading.Id,
        reading.MachineId,
        reading.CollectedAtUtc,
        reading.Latitude,
        reading.Longitude,
        reading.HourMeter,
        reading.Rpm,
        reading.FuelLevelPercent);
}
