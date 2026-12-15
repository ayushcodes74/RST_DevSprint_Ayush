using System.ComponentModel.DataAnnotations;

namespace ExamSphere.Api.Models;

/// <summary>
/// Records a browser or local-camera activity signal observed during an active student exam attempt.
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

    /// <summary>
    /// Optional client-generated idempotency key to prevent duplicate records during retries.
    /// </summary>
    public Guid? ClientEventId { get; set; }

    /// <summary>
    /// Optional duration in seconds for continuous conditions (e.g., face absent duration).
    /// </summary>
    public int? DurationSeconds { get; set; }

    [MaxLength(250)]
    public string? Details { get; set; }

    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;

    public ActivityReviewStatus ReviewStatus { get; set; } = ActivityReviewStatus.Unreviewed;
    public Guid? ReviewedByUserId { get; set; }
    public User? ReviewedByUser { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }

    [MaxLength(500)]
    public string? ReviewerNotes { get; set; }

    public ICollection<ExamActivityReviewAudit> ReviewAudits { get; set; } = new List<ExamActivityReviewAudit>();
}
