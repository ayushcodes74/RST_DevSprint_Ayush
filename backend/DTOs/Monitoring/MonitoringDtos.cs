using System.ComponentModel.DataAnnotations;
using ExamSphere.Api.Models;

namespace ExamSphere.Api.DTOs.Monitoring;

public class LogActivityEventRequestDto
{
    [Required(ErrorMessage = "EventType is required.")]
    [EnumDataType(typeof(ActivityEventType), ErrorMessage = "Invalid browser activity event type.")]
    public ActivityEventType EventType { get; set; }

    [MaxLength(250, ErrorMessage = "Details cannot exceed 250 characters.")]
    public string? Details { get; set; }
}

public class ActivityLogResponseDto
{
    public Guid? Id { get; set; }
    public Guid ExamAttemptId { get; set; }
    public ActivityEventType EventType { get; set; }
    public string? Details { get; set; }
    public DateTime OccurredAtUtc { get; set; }
    public bool Suppressed { get; set; }
}

public class ExamActivityLogItemDto
{
    public Guid Id { get; set; }
    public Guid ExamAttemptId { get; set; }
    public Guid StudentId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public string StudentEmail { get; set; } = string.Empty;
    public ActivityEventType EventType { get; set; }
    public string? Details { get; set; }
    public DateTime OccurredAtUtc { get; set; }
}

public class StudentActivitySummaryDto
{
    public Guid StudentId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public string StudentEmail { get; set; } = string.Empty;
    public Guid ExamAttemptId { get; set; }
    public int TotalEvents { get; set; }
    public Dictionary<ActivityEventType, int> EventCounts { get; set; } = new();
    public DateTime LastEventAtUtc { get; set; }
}

public class ExamActivitySummaryDto
{
    public Guid ExaminationId { get; set; }
    public int TotalEvents { get; set; }
    public IReadOnlyList<StudentActivitySummaryDto> Students { get; set; } = Array.Empty<StudentActivitySummaryDto>();
}
