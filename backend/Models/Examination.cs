using System.ComponentModel.DataAnnotations;

namespace ExamSphere.Api.Models;

/// <summary>
/// Represents an online examination created by an Examiner or Admin.
/// </summary>
public class Examination
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? Description { get; set; }

    public Guid SubjectId { get; set; }
    public Subject Subject { get; set; } = null!;

    public Guid CreatedByUserId { get; set; }
    public User CreatedByUser { get; set; } = null!;

    /// <summary>
    /// Optional time limit in minutes. Null means untimed (bounded only by start/end window if set).
    /// </summary>
    [Range(1, 600)]
    public int? DurationMinutes { get; set; }

    [Range(0, 1000)]
    public int TotalMarks { get; set; }

    [Range(0, 1000)]
    public int PassingMarks { get; set; }

    public DateTime? StartsAtUtc { get; set; }
    public DateTime? EndsAtUtc { get; set; }

    public bool IsPublished { get; set; }

    /// <summary>
    /// Opt-in flag enabling browser webcam permission and local face-presence signals.
    /// </summary>
    public bool RequireCameraMonitoring { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public ICollection<ExamQuestion> ExamQuestions { get; set; } = new List<ExamQuestion>();
    public ICollection<ExamAssignment> ExamAssignments { get; set; } = new List<ExamAssignment>();
}
