using System.Text.Json.Serialization;
using FrotaEmCampo.Api.Endpoints;
using FrotaEmCampo.Api.Services;
using FrotaEmCampo.Domain.Rules;
using FrotaEmCampo.Infrastructure;
using RabbitMQ.Client;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.AddProblemDetails();

builder.Services.AddFrotaInfrastructure(builder.Configuration);
builder.Services.AddSingleton(new UtilizationCalculator(new MachineStatusClassifier()));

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

var postgresConnectionString = builder.Configuration.GetConnectionString("Postgres")!;
var redisConfiguration = builder.Configuration["Redis:Configuration"] ?? "localhost:6379";
var rabbitMqConnectionString = BuildRabbitMqConnectionString(builder.Configuration);

builder.Services.AddHealthChecks()
    .AddNpgSql(postgresConnectionString, name: "postgres")
    .AddRedis(redisConfiguration, name: "redis")
    .AddRabbitMQ(
        _ => new ConnectionFactory { Uri = new Uri(rabbitMqConnectionString) }.CreateConnectionAsync(),
        name: "rabbitmq");

var app = builder.Build();

app.UseExceptionHandler();

app.UseSwagger();
app.UseSwaggerUI();

app.MapMachinesEndpoints();
app.MapAlertsEndpoints();

app.MapHealthChecks("/health");

app.Run();

static string BuildRabbitMqConnectionString(IConfiguration configuration)
{
    var section = configuration.GetSection("RabbitMq");
    var host = section["HostName"] ?? "localhost";
    var port = section["Port"] ?? "5672";
    var user = section["UserName"] ?? "guest";
    var password = section["Password"] ?? "guest";
    var vhost = section["VirtualHost"] ?? "/";
    return $"amqp://{user}:{password}@{host}:{port}{vhost}";
}
