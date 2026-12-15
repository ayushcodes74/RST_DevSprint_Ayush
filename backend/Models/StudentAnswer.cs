namespace ExamSphere.Api.Models;

/// <summary>
/// Stores a student's selected MCQ option for a question within an exam attempt.
/// </summary>
public class StudentAnswer
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ExamAttemptId { get; set; }
    public ExamAttempt ExamAttempt { get; set; } = null!;

    public Guid QuestionId { get; set; }
    public Question Question { get; set; } = null!;

    public McqOption SelectedOption { get; set; }

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}
