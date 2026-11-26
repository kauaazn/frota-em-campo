using FrotaEmCampo.Domain;
using FrotaEmCampo.Infrastructure.Messaging;
using FrotaEmCampo.Infrastructure.Messaging.Contracts;
using FrotaEmCampo.Simulator.Options;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FrotaEmCampo.Simulator;

public class SimulatorHostedService : BackgroundService
{
    private readonly IReadingBatchPublisher _publisher;
    private readonly SimulatorOptions _options;
    private readonly ILogger<SimulatorHostedService> _logger;
    private readonly Random _random = new();

    public SimulatorHostedService(
        IReadingBatchPublisher publisher,
        IOptions<SimulatorOptions> options,
        ILogger<SimulatorHostedService> logger)
    {
        _publisher = publisher;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var machines = SeedMachines.All
            .Select(machine => new MachineSimulator(machine, _options, _random))
            .ToList();

        _logger.LogInformation(
            "Simulating {MachineCount} machine(s), one reading every {IntervalSeconds}s",
            machines.Count,
            _options.TickIntervalSeconds);

        while (!stoppingToken.IsCancellationRequested)
        {
            var now = DateTime.UtcNow;

            foreach (var machine in machines)
            {
                var wasOnline = machine.IsOnline;
                var batch = machine.Tick(now);

                if (batch is null)
                {
                    if (wasOnline)
                        _logger.LogInformation("Machine {MachineName} lost signal", machine.MachineName);

                    continue;
                }

                if (!wasOnline)
                {
                    _logger.LogInformation(
                        "Machine {MachineName} reconnected, flushing {ReadingCount} buffered reading(s)",
                        machine.MachineName,
                        batch.Count);
                }

                await PublishAsync(machine.MachineId, machine.MachineName, batch, stoppingToken);
            }

            await Task.Delay(TimeSpan.FromSeconds(_options.TickIntervalSeconds), stoppingToken);
        }
    }

    private async Task PublishAsync(
        Guid machineId,
        string machineName,
        IReadOnlyList<TelemetryReadingMessage> readings,
        CancellationToken cancellationToken)
    {
        var corrupted = NetworkChaos.Apply(readings, _options, _random);
        var batchMessage = new ReadingBatchMessage(machineId, corrupted);

        await _publisher.PublishAsync(batchMessage, cancellationToken);

        _logger.LogInformation(
            "Published batch of {ReadingCount} reading(s) for machine {MachineName}",
            corrupted.Count,
            machineName);
    }
}
