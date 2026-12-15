namespace ExamSphere.Api.DTOs;

/// <summary>
/// Standard error payload returned by the global exception handler.
/// </summary>
public class ApiErrorResponse
{
    public int StatusCode { get; set; }
    public string Message { get; set; } = string.Empty;
    public string? Detail { get; set; }
}
