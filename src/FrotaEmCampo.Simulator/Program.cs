using FrotaEmCampo.Infrastructure.Messaging;
using FrotaEmCampo.Infrastructure.Options;
using FrotaEmCampo.Simulator;
using FrotaEmCampo.Simulator.Options;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var builder = Host.CreateApplicationBuilder(args);

// The Simulator only ever publishes to RabbitMQ, so it wires up just that part of the
// Infrastructure project instead of the full AddFrotaInfrastructure (which also needs a
// Postgres and a Redis connection string it would never use).
builder.Services.Configure<RabbitMqOptions>(builder.Configuration.GetSection(RabbitMqOptions.SectionName));
builder.Services.AddSingleton<IRabbitMqConnection, RabbitMqConnection>();
builder.Services.AddSingleton<IReadingBatchPublisher, RabbitMqReadingBatchPublisher>();

builder.Services.Configure<SimulatorOptions>(builder.Configuration.GetSection(SimulatorOptions.SectionName));
builder.Services.AddHostedService<SimulatorHostedService>();

var host = builder.Build();
host.Run();
