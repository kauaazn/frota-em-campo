using FrotaEmCampo.Domain.Rules;
using FrotaEmCampo.Infrastructure;
using FrotaEmCampo.Infrastructure.Persistence;
using FrotaEmCampo.Ingestion.Messaging;
using FrotaEmCampo.Ingestion.Options;
using FrotaEmCampo.Ingestion.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddFrotaInfrastructure(builder.Configuration);

builder.Services.Configure<IngestionOptions>(builder.Configuration.GetSection(IngestionOptions.SectionName));

builder.Services.AddSingleton(sp =>
{
    var options = sp.GetRequiredService<IOptions<IngestionOptions>>().Value;
    return new MachineStatusClassifier(options.IdleRpmThreshold);
});

builder.Services.AddSingleton(sp =>
{
    var options = sp.GetRequiredService<IOptions<IngestionOptions>>().Value;
    return new FuelAnomalyDetector(options.FuelDropThresholdPercentPoints, TimeSpan.FromMinutes(options.FuelAnomalyWindowMinutes));
});

builder.Services.AddScoped<IReadingBatchProcessor, ReadingBatchProcessor>();
builder.Services.AddHostedService<ReadingsConsumerHostedService>();

var host = builder.Build();

using (var scope = host.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<FrotaDbContext>();
    await dbContext.Database.MigrateAsync();
}

host.Run();
