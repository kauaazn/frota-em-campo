using System.Text.Json.Serialization;
using FrotaEmCampo.Api.Endpoints;
using FrotaEmCampo.Api.Services;
using FrotaEmCampo.Domain.Rules;
using FrotaEmCampo.Infrastructure;
using RabbitMQ.Client;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.AddProblemDetails();

builder.Services.AddFrotaInfrastructure(builder.Configuration);

var idleRpmThreshold = builder.Configuration.GetValue<int?>("Ingestion:IdleRpmThreshold") ?? MachineStatusClassifier.DefaultIdleRpmThreshold;
var statusClassifier = new MachineStatusClassifier(idleRpmThreshold);
builder.Services.AddSingleton(statusClassifier);
builder.Services.AddSingleton(new UtilizationCalculator(statusClassifier));

builder.Services.AddScoped<IMachinesQueryService, MachinesQueryService>();
builder.Services.AddScoped<IReadingsQueryService, ReadingsQueryService>();
builder.Services.AddScoped<IUtilizationQueryService, UtilizationQueryService>();
builder.Services.AddScoped<IAlertsQueryService, AlertsQueryService>();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new Microsoft.OpenApi.OpenApiInfo
    {
        Title = "Frota em Campo API",
        Version = "v1",
        Description = "Telemetria de frota com coleta offline: consulta de máquinas, leituras, utilização e alertas de combustível."
    });
});

var postgresConnectionString = builder.Configuration.GetConnectionString("Postgres") ?? string.Empty;
var rabbitMqConnectionString = BuildRabbitMqConnectionString(builder.Configuration);

builder.Services.AddHealthChecks()
    .AddNpgSql(postgresConnectionString, name: "postgres")
    .AddRedis(sp => sp.GetRequiredService<IConnectionMultiplexer>(), name: "redis")
    .AddRabbitMQ(
        _ => new ConnectionFactory { Uri = new Uri(rabbitMqConnectionString) }.CreateConnectionAsync(),
        name: "rabbitmq");

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment() || builder.Configuration.GetValue<bool>("Swagger:Enabled"))
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapMachinesEndpoints();
app.MapAlertsEndpoints();

app.MapHealthChecks("/health");

app.Run();

static string BuildRabbitMqConnectionString(IConfiguration configuration)
{
    var section = configuration.GetSection("RabbitMq");
    var host = section["HostName"] ?? "localhost";
    var port = section["Port"] ?? "5672";
    var user = Uri.EscapeDataString(section["UserName"] ?? "guest");
    var password = Uri.EscapeDataString(section["Password"] ?? "guest");
    var rawVhost = section["VirtualHost"] ?? "/";
    var vhost = rawVhost == "/" ? "/" : "/" + Uri.EscapeDataString(rawVhost.TrimStart('/'));
    return $"amqp://{user}:{password}@{host}:{port}{vhost}";
}

public partial class Program;
