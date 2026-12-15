using System.ComponentModel.DataAnnotations;

namespace ExamSphere.Api.Models;

/// <summary>
/// Immutable audit trail entry for Examiner/Admin review decisions on an activity log.
/// </summary>
public class ExamActivityReviewAudit
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ExamActivityLogId { get; set; }
    public ExamActivityLog ExamActivityLog { get; set; } = null!;

    public Guid ReviewerUserId { get; set; }
    public User ReviewerUser { get; set; } = null!;

    public ActivityReviewStatus PreviousStatus { get; set; }
    public ActivityReviewStatus NewStatus { get; set; }

    [MaxLength(500)]
    public string? Notes { get; set; }

    public DateTime ReviewedAtUtc { get; set; } = DateTime.UtcNow;
}
