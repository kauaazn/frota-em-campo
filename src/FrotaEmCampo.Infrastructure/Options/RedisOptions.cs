namespace FrotaEmCampo.Infrastructure.Options;

public class RedisOptions
{
    public const string SectionName = "Redis";

    public string Configuration { get; set; } = "localhost:6379";
    public string KeyPrefix { get; set; } = "frota:machine-state:";
}
