namespace ExamSphere.Api.Models;

/// <summary>
/// Join entity linking an Examination to its Questions and defining display order.
/// </summary>
public class ExamQuestion
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ExaminationId { get; set; }
    public Examination Examination { get; set; } = null!;

    public Guid QuestionId { get; set; }
    public Question Question { get; set; } = null!;

    public int QuestionOrder { get; set; }
}
