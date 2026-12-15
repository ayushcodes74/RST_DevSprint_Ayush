namespace ExamSphere.Api.DTOs;

/// <summary>
/// Standard error payload returned for validation errors, auth failures, and unhandled exceptions.
/// </summary>
public class ApiErrorResponse
{
    public int StatusCode { get; set; }
    public string Message { get; set; } = string.Empty;
    public string? Detail { get; set; }
    public IDictionary<string, string[]>? Errors { get; set; }
}
