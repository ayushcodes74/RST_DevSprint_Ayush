using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs.Questions;
using ExamSphere.Api.Exceptions;
using ExamSphere.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

public class QuestionService : IQuestionService
{
    private readonly AppDbContext _db;

    public QuestionService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<QuestionResponseDto>> GetAllAsync(
        Guid? subjectId,
        Guid currentUserId,
        UserRole currentRole)
    {
        var query = _db.Questions
            .AsNoTracking()
            .Include(q => q.Subject)
            .AsQueryable();

        if (currentRole != UserRole.Admin)
        {
            query = query.Where(q => q.CreatedByUserId == currentUserId);
        }

        if (subjectId.HasValue)
        {
            query = query.Where(q => q.SubjectId == subjectId.Value);
        }

        return await query
            .OrderByDescending(q => q.CreatedAtUtc)
            .Select(q => MapToDto(q))
            .ToListAsync();
    }

    public async Task<QuestionResponseDto> GetByIdAsync(Guid id, Guid currentUserId, UserRole currentRole)
    {
        var question = await _db.Questions
            .AsNoTracking()
            .Include(q => q.Subject)
            .FirstOrDefaultAsync(q => q.Id == id)
            ?? throw new NotFoundException($"Question '{id}' was not found.");

        EnsureCanManage(question, currentUserId, currentRole);
        return MapToDto(question);
    }

    public async Task<QuestionResponseDto> CreateAsync(CreateQuestionRequestDto request, Guid currentUserId)
    {
        ValidateOptions(request);

        var subject = await _db.Subjects
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == request.SubjectId)
            ?? throw new NotFoundException($"Subject '{request.SubjectId}' was not found.");

        var question = new Question
        {
            SubjectId = subject.Id,
            Prompt = request.Prompt.Trim(),
            OptionA = request.OptionA.Trim(),
            OptionB = request.OptionB.Trim(),
            OptionC = request.OptionC.Trim(),
            OptionD = request.OptionD.Trim(),
            CorrectOption = request.CorrectOption,
            Marks = request.Marks,
            Difficulty = request.Difficulty,
            CreatedByUserId = currentUserId
        };

        _db.Questions.Add(question);
        await _db.SaveChangesAsync();

        question.Subject = subject;
        return MapToDto(question);
    }

    public async Task<QuestionResponseDto> UpdateAsync(
        Guid id,
        UpdateQuestionRequestDto request,
        Guid currentUserId,
        UserRole currentRole)
    {
        ValidateOptions(request);

        var question = await _db.Questions
            .Include(q => q.Subject)
            .FirstOrDefaultAsync(q => q.Id == id)
            ?? throw new NotFoundException($"Question '{id}' was not found.");

        EnsureCanManage(question, currentUserId, currentRole);

        var subject = await _db.Subjects
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == request.SubjectId)
            ?? throw new NotFoundException($"Subject '{request.SubjectId}' was not found.");

        question.SubjectId = subject.Id;
        question.Prompt = request.Prompt.Trim();
        question.OptionA = request.OptionA.Trim();
        question.OptionB = request.OptionB.Trim();
        question.OptionC = request.OptionC.Trim();
        question.OptionD = request.OptionD.Trim();
        question.CorrectOption = request.CorrectOption;
        question.Marks = request.Marks;
        question.Difficulty = request.Difficulty;

        await _db.SaveChangesAsync();

        question.Subject = subject;
        return MapToDto(question);
    }

    public async Task DeleteAsync(Guid id, Guid currentUserId, UserRole currentRole)
    {
        var question = await _db.Questions.FirstOrDefaultAsync(q => q.Id == id)
            ?? throw new NotFoundException($"Question '{id}' was not found.");

        EnsureCanManage(question, currentUserId, currentRole);

        var usedInExam = await _db.ExamQuestions.AnyAsync(eq => eq.QuestionId == id);
        if (usedInExam)
        {
            throw new ConflictException("Cannot delete a question that is already included in an examination.");
        }

        _db.Questions.Remove(question);
        await _db.SaveChangesAsync();
    }

    private static void EnsureCanManage(Question question, Guid currentUserId, UserRole currentRole)
    {
        if (currentRole != UserRole.Admin && question.CreatedByUserId != currentUserId)
        {
            throw new ForbiddenException("You do not have permission to access or modify this question.");
        }
    }

    private static void ValidateOptions(CreateQuestionRequestDto request)
    {
        if (string.IsNullOrWhiteSpace(request.Prompt) ||
            string.IsNullOrWhiteSpace(request.OptionA) ||
            string.IsNullOrWhiteSpace(request.OptionB) ||
            string.IsNullOrWhiteSpace(request.OptionC) ||
            string.IsNullOrWhiteSpace(request.OptionD))
        {
            throw new BadRequestException("Question prompt and all four MCQ options (A, B, C, D) must be non-empty.");
        }
    }

    private static QuestionResponseDto MapToDto(Question q) => new()
    {
        Id = q.Id,
        SubjectId = q.SubjectId,
        SubjectName = q.Subject.Name,
        Prompt = q.Prompt,
        OptionA = q.OptionA,
        OptionB = q.OptionB,
        OptionC = q.OptionC,
        OptionD = q.OptionD,
        CorrectOption = q.CorrectOption,
        Marks = q.Marks,
        Difficulty = q.Difficulty,
        CreatedByUserId = q.CreatedByUserId,
        CreatedAtUtc = q.CreatedAtUtc
    };
}
