using System.ComponentModel.DataAnnotations;
using ExamSphere.Api.DTOs.Questions;
using ExamSphere.Api.Models;

namespace ExamSphere.Api.DTOs.Attempts;

public class SaveAnswerRequestDto
{
    [Required(ErrorMessage = "QuestionId is required.")]
    public Guid QuestionId { get; set; }

    [Required(ErrorMessage = "SelectedOption is required (A, B, C, or D).")]
    [EnumDataType(typeof(McqOption), ErrorMessage = "SelectedOption must be A, B, C, or D.")]
    public McqOption SelectedOption { get; set; }
}

public class SavedAnswerDto
{
    public Guid QuestionId { get; set; }
    public McqOption SelectedOption { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

/// <summary>
/// Active attempt details returned to the student. Never exposes CorrectOption.
/// </summary>
public class ExamAttemptDto
{
    public Guid Id { get; set; }
    public Guid ExaminationId { get; set; }
    public string ExaminationTitle { get; set; } = string.Empty;
    public string SubjectName { get; set; } = string.Empty;
    public AttemptStatus Status { get; set; }
    public DateTime StartedAtUtc { get; set; }
    public DateTime? DeadlineUtc { get; set; }
    public DateTime? SubmittedAtUtc { get; set; }
    public int? DurationMinutes { get; set; }
    public int TotalMarks { get; set; }
    public int PassingMarks { get; set; }
    public bool RequireCameraMonitoring { get; set; }
    public IReadOnlyList<StudentQuestionDto> Questions { get; set; } = Array.Empty<StudentQuestionDto>();
    public IReadOnlyList<SavedAnswerDto> SavedAnswers { get; set; } = Array.Empty<SavedAnswerDto>();
}

/// <summary>
/// Finalized exam result returned to a student. Never exposes CorrectOption.
/// </summary>
public class AttemptResultDto
{
    public Guid AttemptId { get; set; }
    public Guid ExaminationId { get; set; }
    public string ExaminationTitle { get; set; } = string.Empty;
    public string SubjectName { get; set; } = string.Empty;
    public AttemptStatus Status { get; set; }
    public DateTime StartedAtUtc { get; set; }
    public DateTime? DeadlineUtc { get; set; }
    public DateTime SubmittedAtUtc { get; set; }
    public DateTime EvaluatedAtUtc { get; set; }
    public int ObtainedMarks { get; set; }
    public int TotalMarks { get; set; }
    public int PassingMarks { get; set; }
    public double Percentage { get; set; }
    public bool IsPassed { get; set; }
}

/// <summary>
/// Result summary returned to Examiners (for their own exams) and Admins.
/// </summary>
public class ExamResultSummaryDto
{
    public Guid AttemptId { get; set; }
    public Guid ExaminationId { get; set; }
    public Guid StudentId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public string StudentEmail { get; set; } = string.Empty;
    public AttemptStatus Status { get; set; }
    public DateTime StartedAtUtc { get; set; }
    public DateTime SubmittedAtUtc { get; set; }
    public DateTime EvaluatedAtUtc { get; set; }
    public int ObtainedMarks { get; set; }
    public int TotalMarks { get; set; }
    public int PassingMarks { get; set; }
    public double Percentage { get; set; }
    public bool IsPassed { get; set; }
}
