using System.ComponentModel.DataAnnotations;
using ExamSphere.Api.DTOs.Questions;
using ExamSphere.Api.Models;

namespace ExamSphere.Api.DTOs.Examinations;

public class CreateExaminationRequestDto
{
    [Required(ErrorMessage = "Examination title is required.")]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? Description { get; set; }

    [Required(ErrorMessage = "SubjectId is required.")]
    public Guid SubjectId { get; set; }

    public List<Guid> QuestionIds { get; set; } = new();

    /// <summary>
    /// Optional total marks. If omitted, calculated automatically from selected questions.
    /// If provided, must equal the sum of selected question marks.
    /// </summary>
    [Range(0, 1000)]
    public int? TotalMarks { get; set; }

    [Range(0, 1000, ErrorMessage = "PassingMarks must be 0 or greater.")]
    public int PassingMarks { get; set; }

    public DateTime? StartsAtUtc { get; set; }
    public DateTime? EndsAtUtc { get; set; }

    [Range(1, 600, ErrorMessage = "DurationMinutes must be between 1 and 600.")]
    public int? DurationMinutes { get; set; }

    public bool IsPublished { get; set; }
    public bool RequireCameraMonitoring { get; set; }

    public List<Guid> AssignedStudentIds { get; set; } = new();
}

public class UpdateExaminationRequestDto
{
    [Required(ErrorMessage = "Examination title is required.")]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? Description { get; set; }

    [Required(ErrorMessage = "SubjectId is required.")]
    public Guid SubjectId { get; set; }

    public List<Guid> QuestionIds { get; set; } = new();

    [Range(0, 1000)]
    public int? TotalMarks { get; set; }

    [Range(0, 1000, ErrorMessage = "PassingMarks must be 0 or greater.")]
    public int PassingMarks { get; set; }

    public DateTime? StartsAtUtc { get; set; }
    public DateTime? EndsAtUtc { get; set; }

    [Range(1, 600, ErrorMessage = "DurationMinutes must be between 1 and 600.")]
    public int? DurationMinutes { get; set; }

    public bool IsPublished { get; set; }
    public bool RequireCameraMonitoring { get; set; }
}

public class PublishExaminationRequestDto
{
    public bool IsPublished { get; set; }
}

public class AssignStudentsRequestDto
{
    [Required(ErrorMessage = "At least one StudentId is required.")]
    [MinLength(1, ErrorMessage = "At least one StudentId is required.")]
    public List<Guid> StudentIds { get; set; } = new();
}

public class ExaminationSummaryDto
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public Guid SubjectId { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public int? DurationMinutes { get; set; }
    public int TotalMarks { get; set; }
    public int PassingMarks { get; set; }
    public DateTime? StartsAtUtc { get; set; }
    public DateTime? EndsAtUtc { get; set; }
    public bool IsPublished { get; set; }
    public bool RequireCameraMonitoring { get; set; }
    public int QuestionCount { get; set; }
    public int AssignedStudentCount { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public class ExamQuestionDetailDto
{
    public int QuestionOrder { get; set; }
    public QuestionResponseDto Question { get; set; } = null!;
}

public class ExamAssignmentDto
{
    public Guid Id { get; set; }
    public Guid StudentId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public string StudentEmail { get; set; } = string.Empty;
    public AssignmentStatus Status { get; set; }
    public DateTime AssignedAtUtc { get; set; }
}

public class ExaminationDetailDto
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Guid SubjectId { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public int? DurationMinutes { get; set; }
    public int TotalMarks { get; set; }
    public int PassingMarks { get; set; }
    public DateTime? StartsAtUtc { get; set; }
    public DateTime? EndsAtUtc { get; set; }
    public bool IsPublished { get; set; }
    public bool RequireCameraMonitoring { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public IReadOnlyList<ExamQuestionDetailDto> Questions { get; set; } = Array.Empty<ExamQuestionDetailDto>();
    public IReadOnlyList<ExamAssignmentDto> AssignedStudents { get; set; } = Array.Empty<ExamAssignmentDto>();
}

/// <summary>
/// Student-facing examination paper. Never includes CorrectOption.
/// </summary>
public class StudentExamPaperDto
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public int? DurationMinutes { get; set; }
    public int TotalMarks { get; set; }
    public int PassingMarks { get; set; }
    public DateTime? StartsAtUtc { get; set; }
    public DateTime? EndsAtUtc { get; set; }
    public bool RequireCameraMonitoring { get; set; }
    public IReadOnlyList<StudentQuestionDto> Questions { get; set; } = Array.Empty<StudentQuestionDto>();
}
