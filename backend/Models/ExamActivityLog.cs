using System.ComponentModel.DataAnnotations;

namespace ExamSphere.Api.Models;

/// <summary>
/// Records a browser activity event observed during an active student exam attempt.
/// </summary>
public class ExamActivityLog
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ExamAttemptId { get; set; }
    public ExamAttempt ExamAttempt { get; set; } = null!;

    public Guid ExaminationId { get; set; }
    public Examination Examination { get; set; } = null!;

    public Guid StudentId { get; set; }
    public User Student { get; set; } = null!;

    public ActivityEventType EventType { get; set; }

    [MaxLength(250)]
    public string? Details { get; set; }

    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;
}
