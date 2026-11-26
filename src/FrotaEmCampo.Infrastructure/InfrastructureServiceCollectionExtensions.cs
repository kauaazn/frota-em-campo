using FrotaEmCampo.Infrastructure.Caching;
using FrotaEmCampo.Infrastructure.Messaging;
using FrotaEmCampo.Infrastructure.Options;
using FrotaEmCampo.Infrastructure.Persistence;
using FrotaEmCampo.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace FrotaEmCampo.Infrastructure;

public static class InfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddFrotaInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<FrotaDbContext>(options =>
            options.UseNpgsql(configuration.GetConnectionString("Postgres")));

        services.AddScoped<IMachineRepository, MachineRepository>();
        services.AddScoped<ITelemetryReadingRepository, TelemetryReadingRepository>();
        services.AddScoped<IFuelAlertRepository, FuelAlertRepository>();

        services.Configure<RabbitMqOptions>(configuration.GetSection(RabbitMqOptions.SectionName));
        services.AddSingleton<IRabbitMqConnection, RabbitMqConnection>();
        services.AddSingleton<IReadingBatchPublisher, RabbitMqReadingBatchPublisher>();

        services.Configure<RedisOptions>(configuration.GetSection(RedisOptions.SectionName));
        services.AddSingleton<IConnectionMultiplexer>(sp =>
        {
            var redisOptions = configuration.GetSection(RedisOptions.SectionName).Get<RedisOptions>() ?? new RedisOptions();
            return ConnectionMultiplexer.Connect(redisOptions.Configuration);
        });
        services.AddSingleton<IMachineStateCache, RedisMachineStateCache>();

        return services;
    }
}
