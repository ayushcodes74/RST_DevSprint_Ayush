namespace ExamSphere.Api.Models;

/// <summary>
/// Tracks an Examination assigned to a specific Student.
/// </summary>
public class ExamAssignment
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ExaminationId { get; set; }
    public Examination Examination { get; set; } = null!;

    public Guid StudentId { get; set; }
    public User Student { get; set; } = null!;

    public DateTime AssignedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? StartedAtUtc { get; set; }
    public DateTime? SubmittedAtUtc { get; set; }
    public int? Score { get; set; }

    public AssignmentStatus Status { get; set; } = AssignmentStatus.Assigned;
}
