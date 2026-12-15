namespace ExamSphere.Api.Models;

/// <summary>
/// Represents a single student attempt at an assigned examination.
/// </summary>
public class ExamAttempt
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ExamAssignmentId { get; set; }
    public ExamAssignment ExamAssignment { get; set; } = null!;

    public Guid ExaminationId { get; set; }
    public Examination Examination { get; set; } = null!;

    public Guid StudentId { get; set; }
    public User Student { get; set; } = null!;

    public AttemptStatus Status { get; set; } = AttemptStatus.InProgress;

    public DateTime StartedAtUtc { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Server-enforced deadline (earliest of StartsAt+DurationMinutes and Examination.EndsAtUtc).
    /// </summary>
    public DateTime? DeadlineUtc { get; set; }

    public DateTime? SubmittedAtUtc { get; set; }
    public int? ObtainedMarks { get; set; }
    public bool? IsPassed { get; set; }
    public DateTime? EvaluatedAtUtc { get; set; }

    public ICollection<StudentAnswer> Answers { get; set; } = new List<StudentAnswer>();
}
