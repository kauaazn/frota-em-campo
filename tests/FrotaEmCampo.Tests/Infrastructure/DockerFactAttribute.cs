namespace FrotaEmCampo.Tests.Infrastructure;

/// <summary>
/// Marks a test that needs Docker (Testcontainers spin up real Postgres/Redis). CI always has
/// Docker and runs these; locally, without Docker, they are reported as skipped instead of failing.
/// </summary>
public sealed class DockerFactAttribute : FactAttribute
{
    public DockerFactAttribute()
    {
        if (!DockerAvailability.IsAvailable)
        {
            Skip = "Docker is not available in this environment";
        }
    }
}
