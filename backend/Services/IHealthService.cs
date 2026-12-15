using ExamSphere.Api.DTOs;

namespace ExamSphere.Api.Services;

/// <summary>
/// Provides application health information.
/// </summary>
public interface IHealthService
{
    HealthStatusDto GetHealthStatus();
}
