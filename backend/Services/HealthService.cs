using ExamSphere.Api.DTOs;

namespace ExamSphere.Api.Services;

/// <summary>
/// Builds the current API health status using the active hosting environment.
/// </summary>
public class HealthService : IHealthService
{
    private readonly IHostEnvironment _environment;

    public HealthService(IHostEnvironment environment)
    {
        _environment = environment;
    }

    public HealthStatusDto GetHealthStatus()
    {
        return new HealthStatusDto
        {
            Status = "Healthy",
            Service = "ExamSphere API",
            Environment = _environment.EnvironmentName,
            TimestampUtc = DateTime.UtcNow
        };
    }
}
