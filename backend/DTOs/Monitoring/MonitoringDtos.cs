using System.ComponentModel.DataAnnotations;
using ExamSphere.Api.Models;
using ExamSphere.Api.Services;

namespace ExamSphere.Api.DTOs.Monitoring;

public class LogActivityEventRequestDto
{
    [Required(ErrorMessage = "EventType is required.")]
    [EnumDataType(typeof(ActivityEventType), ErrorMessage = "Invalid browser activity event type.")]
    public ActivityEventType EventType { get; set; }

    public Guid? ClientEventId { get; set; }

    [Range(0, 86400, ErrorMessage = "DurationSeconds must be between 0 and 86400.")]
    public int? DurationSeconds { get; set; }

    [MaxLength(250, ErrorMessage = "Details cannot exceed 250 characters.")]
    public string? Details { get; set; }
}

public class BatchLogActivityRequestDto
{
    [Required(ErrorMessage = "Events list is required.")]
    [MinLength(1, ErrorMessage = "At least one event is required.")]
    [MaxLength(25, ErrorMessage = "A batch cannot exceed 25 events.")]
    public List<LogActivityEventRequestDto> Events { get; set; } = new();
}

public class ActivityLogResponseDto
{
    public Guid? Id { get; set; }
    public Guid ExamAttemptId { get; set; }
    public ActivityEventType EventType { get; set; }
    public Guid? ClientEventId { get; set; }
    public int? DurationSeconds { get; set; }
    public string? Details { get; set; }
    public DateTime OccurredAtUtc { get; set; }
    public bool Suppressed { get; set; }
}

public class ActivityReviewAuditDto
{
    public Guid Id { get; set; }
    public Guid ReviewerUserId { get; set; }
    public string ReviewerName { get; set; } = string.Empty;
    public ActivityReviewStatus PreviousStatus { get; set; }
    public ActivityReviewStatus NewStatus { get; set; }
    public string? Notes { get; set; }
    public DateTime ReviewedAtUtc { get; set; }
}

public class ExamActivityLogItemDto
{
    public Guid Id { get; set; }
    public Guid ExamAttemptId { get; set; }
    public AttemptStatus AttemptStatus { get; set; }
    public Guid StudentId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public string StudentEmail { get; set; } = string.Empty;
    public ActivityEventType EventType { get; set; }
    public int? DurationSeconds { get; set; }
    public string? Details { get; set; }
    public DateTime OccurredAtUtc { get; set; }
    public ActivityReviewStatus ReviewStatus { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    public string? ReviewerNotes { get; set; }
    public IReadOnlyList<ActivityReviewAuditDto> ReviewAudits { get; set; } = Array.Empty<ActivityReviewAuditDto>();
}

public class ActivityLogFilterDto
{
    public Guid? StudentId { get; set; }
    public ActivityEventType? EventType { get; set; }
    public ActivityReviewStatus? ReviewStatus { get; set; }
    public DateTime? FromUtc { get; set; }
    public DateTime? ToUtc { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 50;
}

public class PagedActivityLogsDto
{
    public IReadOnlyList<ExamActivityLogItemDto> Items { get; set; } = Array.Empty<ExamActivityLogItemDto>();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}

public class ReviewActivityLogRequestDto
{
    [Required(ErrorMessage = "NewStatus is required.")]
    [EnumDataType(typeof(ActivityReviewStatus), ErrorMessage = "Invalid review status.")]
    public ActivityReviewStatus NewStatus { get; set; }

    [MaxLength(500, ErrorMessage = "Reviewer notes cannot exceed 500 characters.")]
    public string? Notes { get; set; }
}

public class StudentActivitySummaryDto
{
    public Guid StudentId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public string StudentEmail { get; set; } = string.Empty;
    public Guid ExamAttemptId { get; set; }
    public AttemptStatus AttemptStatus { get; set; }
    public int TotalEvents { get; set; }
    public Dictionary<ActivityEventType, int> EventCounts { get; set; } = new();
    public int ReviewPriorityScore { get; set; }
    public string ReviewPriorityLabel { get; set; } = ReviewPriorityCalculator.LowPriorityLabel;
    public IReadOnlyList<string> ReviewPriorityReasons { get; set; } = Array.Empty<string>();
    public DateTime LastEventAtUtc { get; set; }
}

public class ExamActivitySummaryDto
{
    public Guid ExaminationId { get; set; }
    public int TotalEvents { get; set; }
    public IReadOnlyList<StudentActivitySummaryDto> Students { get; set; } = Array.Empty<StudentActivitySummaryDto>();
}
