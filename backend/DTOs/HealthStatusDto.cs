namespace ExamSphere.Api.DTOs;

/// <summary>
/// Data returned by the health-check endpoint to confirm the API is running.
/// </summary>
public class HealthStatusDto
{
    public string Status { get; set; } = string.Empty;
    public string Service { get; set; } = string.Empty;
    public string Environment { get; set; } = string.Empty;
    public DateTime TimestampUtc { get; set; }
}
