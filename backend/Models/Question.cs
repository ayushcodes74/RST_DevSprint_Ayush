using System.ComponentModel.DataAnnotations;

namespace ExamSphere.Api.Models;

/// <summary>
/// Multiple-choice question with four options and one correct answer.
/// </summary>
public class Question
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid SubjectId { get; set; }
    public Subject Subject { get; set; } = null!;

    [Required]
    [MaxLength(2000)]
    public string Prompt { get; set; } = string.Empty;

    [Required]
    [MaxLength(500)]
    public string OptionA { get; set; } = string.Empty;

    [Required]
    [MaxLength(500)]
    public string OptionB { get; set; } = string.Empty;

    [Required]
    [MaxLength(500)]
    public string OptionC { get; set; } = string.Empty;

    [Required]
    [MaxLength(500)]
    public string OptionD { get; set; } = string.Empty;

    /// <summary>
    /// Correct MCQ choice (A, B, C, or D). Never expose to student-facing endpoints.
    /// </summary>
    [Required]
    public McqOption CorrectOption { get; set; }

    [Range(1, 100)]
    public int Marks { get; set; } = 1;

    [Required]
    public DifficultyLevel Difficulty { get; set; } = DifficultyLevel.Medium;

    public Guid? CreatedByUserId { get; set; }
    public User? CreatedByUser { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public ICollection<ExamQuestion> ExamQuestions { get; set; } = new List<ExamQuestion>();
}
