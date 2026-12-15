using System.ComponentModel.DataAnnotations;
using ExamSphere.Api.Models;

namespace ExamSphere.Api.DTOs.Questions;

public class CreateQuestionRequestDto
{
    [Required(ErrorMessage = "SubjectId is required.")]
    public Guid SubjectId { get; set; }

    [Required(ErrorMessage = "Question prompt is required.")]
    [MaxLength(2000)]
    public string Prompt { get; set; } = string.Empty;

    [Required(ErrorMessage = "Option A is required.")]
    [MaxLength(500)]
    public string OptionA { get; set; } = string.Empty;

    [Required(ErrorMessage = "Option B is required.")]
    [MaxLength(500)]
    public string OptionB { get; set; } = string.Empty;

    [Required(ErrorMessage = "Option C is required.")]
    [MaxLength(500)]
    public string OptionC { get; set; } = string.Empty;

    [Required(ErrorMessage = "Option D is required.")]
    [MaxLength(500)]
    public string OptionD { get; set; } = string.Empty;

    [Required(ErrorMessage = "CorrectOption is required (A, B, C, or D).")]
    [EnumDataType(typeof(McqOption))]
    public McqOption CorrectOption { get; set; }

    [Range(1, 100, ErrorMessage = "Marks must be between 1 and 100.")]
    public int Marks { get; set; } = 1;

    [Required(ErrorMessage = "Difficulty is required (Easy, Medium, or Hard).")]
    [EnumDataType(typeof(DifficultyLevel))]
    public DifficultyLevel Difficulty { get; set; } = DifficultyLevel.Medium;
}

public class UpdateQuestionRequestDto : CreateQuestionRequestDto
{
}

public class QuestionResponseDto
{
    public Guid Id { get; set; }
    public Guid SubjectId { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public string Prompt { get; set; } = string.Empty;
    public string OptionA { get; set; } = string.Empty;
    public string OptionB { get; set; } = string.Empty;
    public string OptionC { get; set; } = string.Empty;
    public string OptionD { get; set; } = string.Empty;
    public McqOption CorrectOption { get; set; }
    public int Marks { get; set; }
    public DifficultyLevel Difficulty { get; set; }
    public Guid? CreatedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

/// <summary>
/// Student-facing question DTO. Intentionally omits CorrectOption so answers are never exposed.
/// </summary>
public class StudentQuestionDto
{
    public Guid Id { get; set; }
    public int QuestionOrder { get; set; }
    public string Prompt { get; set; } = string.Empty;
    public string OptionA { get; set; } = string.Empty;
    public string OptionB { get; set; } = string.Empty;
    public string OptionC { get; set; } = string.Empty;
    public string OptionD { get; set; } = string.Empty;
    public int Marks { get; set; }
    public DifficultyLevel Difficulty { get; set; }
}
