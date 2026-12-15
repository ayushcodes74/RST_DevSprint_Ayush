using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs.Auth;
using ExamSphere.Api.DTOs.Examinations;
using ExamSphere.Api.DTOs.Questions;
using ExamSphere.Api.Exceptions;
using ExamSphere.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

public class ExaminationService : IExaminationService
{
    private readonly AppDbContext _db;

    public ExaminationService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<ExaminationSummaryDto>> GetAllAsync(Guid currentUserId, UserRole currentRole)
    {
        var query = _db.Examinations
            .AsNoTracking()
            .AsQueryable();

        if (currentRole != UserRole.Admin)
        {
            query = query.Where(e => e.CreatedByUserId == currentUserId);
        }

        return await query
            .OrderByDescending(e => e.CreatedAtUtc)
            .Select(e => new ExaminationSummaryDto
            {
                Id = e.Id,
                Title = e.Title,
                SubjectId = e.SubjectId,
                SubjectName = e.Subject.Name,
                DurationMinutes = e.DurationMinutes,
                TotalMarks = e.TotalMarks,
                PassingMarks = e.PassingMarks,
                StartsAtUtc = e.StartsAtUtc,
                EndsAtUtc = e.EndsAtUtc,
                IsPublished = e.IsPublished,
                QuestionCount = e.ExamQuestions.Count,
                AssignedStudentCount = e.ExamAssignments.Count,
                CreatedByUserId = e.CreatedByUserId,
                CreatedAtUtc = e.CreatedAtUtc
            })
            .ToListAsync();
    }

    public async Task<ExaminationDetailDto> GetByIdAsync(Guid id, Guid currentUserId, UserRole currentRole)
    {
        var exam = await LoadExaminationDetailAsync(id)
            ?? throw new NotFoundException($"Examination '{id}' was not found.");

        EnsureCanManage(exam, currentUserId, currentRole);
        return MapToDetailDto(exam);
    }

    public async Task<ExaminationDetailDto> CreateAsync(
        CreateExaminationRequestDto request,
        Guid currentUserId,
        UserRole currentRole)
    {
        var subject = await _db.Subjects
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == request.SubjectId)
            ?? throw new NotFoundException($"Subject '{request.SubjectId}' was not found.");

        ValidateSchedule(request.StartsAtUtc, request.EndsAtUtc);

        var orderedQuestions = await ResolveAndValidateQuestionsAsync(
            request.QuestionIds,
            subject.Id,
            currentUserId,
            currentRole);

        var totalMarks = CalculateAndValidateMarks(
            orderedQuestions,
            request.TotalMarks,
            request.PassingMarks,
            request.IsPublished);

        var studentIds = request.AssignedStudentIds.Distinct().ToList();
        if (studentIds.Count > 0)
        {
            await ValidateStudentsExistAsync(studentIds);
        }

        var exam = new Examination
        {
            Title = request.Title.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            SubjectId = subject.Id,
            CreatedByUserId = currentUserId,
            DurationMinutes = request.DurationMinutes,
            TotalMarks = totalMarks,
            PassingMarks = request.PassingMarks,
            StartsAtUtc = request.StartsAtUtc,
            EndsAtUtc = request.EndsAtUtc,
            IsPublished = request.IsPublished,
            RequireCameraMonitoring = request.RequireCameraMonitoring
        };

        for (var i = 0; i < orderedQuestions.Count; i++)
        {
            exam.ExamQuestions.Add(new ExamQuestion
            {
                QuestionId = orderedQuestions[i].Id,
                QuestionOrder = i + 1
            });
        }

        foreach (var studentId in studentIds)
        {
            exam.ExamAssignments.Add(new ExamAssignment
            {
                StudentId = studentId,
                Status = AssignmentStatus.Assigned
            });
        }

        _db.Examinations.Add(exam);
        await _db.SaveChangesAsync();

        var created = await LoadExaminationDetailAsync(exam.Id);
        return MapToDetailDto(created!);
    }

    public async Task<ExaminationDetailDto> UpdateAsync(
        Guid id,
        UpdateExaminationRequestDto request,
        Guid currentUserId,
        UserRole currentRole)
    {
        var exam = await _db.Examinations
            .Include(e => e.ExamQuestions)
            .FirstOrDefaultAsync(e => e.Id == id)
            ?? throw new NotFoundException($"Examination '{id}' was not found.");

        EnsureCanManage(exam, currentUserId, currentRole);

        var subject = await _db.Subjects
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == request.SubjectId)
            ?? throw new NotFoundException($"Subject '{request.SubjectId}' was not found.");

        ValidateSchedule(request.StartsAtUtc, request.EndsAtUtc);

        var orderedQuestions = await ResolveAndValidateQuestionsAsync(
            request.QuestionIds,
            subject.Id,
            currentUserId,
            currentRole);

        var totalMarks = CalculateAndValidateMarks(
            orderedQuestions,
            request.TotalMarks,
            request.PassingMarks,
            request.IsPublished);

        exam.Title = request.Title.Trim();
        exam.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        exam.SubjectId = subject.Id;
        exam.DurationMinutes = request.DurationMinutes;
        exam.TotalMarks = totalMarks;
        exam.PassingMarks = request.PassingMarks;
        exam.StartsAtUtc = request.StartsAtUtc;
        exam.EndsAtUtc = request.EndsAtUtc;
        exam.IsPublished = request.IsPublished;
        exam.RequireCameraMonitoring = request.RequireCameraMonitoring;

        var existingByQuestionId = exam.ExamQuestions.ToDictionary(eq => eq.QuestionId);
        var desiredQuestionIds = orderedQuestions.Select(q => q.Id).ToHashSet();

        var toRemove = exam.ExamQuestions
            .Where(eq => !desiredQuestionIds.Contains(eq.QuestionId))
            .ToList();

        if (toRemove.Count > 0)
        {
            _db.ExamQuestions.RemoveRange(toRemove);
        }

        for (var i = 0; i < orderedQuestions.Count; i++)
        {
            var questionId = orderedQuestions[i].Id;
            var order = i + 1;

            if (existingByQuestionId.TryGetValue(questionId, out var existing))
            {
                existing.QuestionOrder = order;
            }
            else
            {
                _db.ExamQuestions.Add(new ExamQuestion
                {
                    ExaminationId = exam.Id,
                    QuestionId = questionId,
                    QuestionOrder = order
                });
            }
        }

        await _db.SaveChangesAsync();

        var updated = await LoadExaminationDetailAsync(exam.Id);
        return MapToDetailDto(updated!);
    }

    public async Task<ExaminationDetailDto> SetPublishedAsync(
        Guid id,
        bool isPublished,
        Guid currentUserId,
        UserRole currentRole)
    {
        var exam = await _db.Examinations
            .Include(e => e.ExamQuestions)
            .FirstOrDefaultAsync(e => e.Id == id)
            ?? throw new NotFoundException($"Examination '{id}' was not found.");

        EnsureCanManage(exam, currentUserId, currentRole);

        if (isPublished && exam.ExamQuestions.Count == 0)
        {
            throw new BadRequestException("Cannot publish an examination with zero questions.");
        }

        exam.IsPublished = isPublished;
        await _db.SaveChangesAsync();

        var updated = await LoadExaminationDetailAsync(exam.Id);
        return MapToDetailDto(updated!);
    }

    public async Task DeleteAsync(Guid id, Guid currentUserId, UserRole currentRole)
    {
        var exam = await _db.Examinations.FirstOrDefaultAsync(e => e.Id == id)
            ?? throw new NotFoundException($"Examination '{id}' was not found.");

        EnsureCanManage(exam, currentUserId, currentRole);

        _db.Examinations.Remove(exam);
        await _db.SaveChangesAsync();
    }

    public async Task<IReadOnlyList<ExamAssignmentDto>> AssignStudentsAsync(
        Guid id,
        AssignStudentsRequestDto request,
        Guid currentUserId,
        UserRole currentRole)
    {
        var exam = await _db.Examinations
            .Include(e => e.ExamAssignments)
            .FirstOrDefaultAsync(e => e.Id == id)
            ?? throw new NotFoundException($"Examination '{id}' was not found.");

        EnsureCanManage(exam, currentUserId, currentRole);

        var distinctStudentIds = request.StudentIds.Distinct().ToList();
        await ValidateStudentsExistAsync(distinctStudentIds);

        var existingStudentIds = exam.ExamAssignments
            .Select(ea => ea.StudentId)
            .ToHashSet();

        foreach (var studentId in distinctStudentIds)
        {
            if (!existingStudentIds.Contains(studentId))
            {
                _db.ExamAssignments.Add(new ExamAssignment
                {
                    ExaminationId = exam.Id,
                    StudentId = studentId,
                    Status = AssignmentStatus.Assigned
                });
            }
        }

        await _db.SaveChangesAsync();

        return await _db.ExamAssignments
            .AsNoTracking()
            .Where(ea => ea.ExaminationId == exam.Id)
            .OrderBy(ea => ea.Student.FullName)
            .Select(ea => new ExamAssignmentDto
            {
                Id = ea.Id,
                StudentId = ea.StudentId,
                StudentName = ea.Student.FullName,
                StudentEmail = ea.Student.Email,
                Status = ea.Status,
                AssignedAtUtc = ea.AssignedAtUtc
            })
            .ToListAsync();
    }

    public async Task UnassignStudentAsync(Guid id, Guid studentId, Guid currentUserId, UserRole currentRole)
    {
        var exam = await _db.Examinations.FirstOrDefaultAsync(e => e.Id == id)
            ?? throw new NotFoundException($"Examination '{id}' was not found.");

        EnsureCanManage(exam, currentUserId, currentRole);

        var assignment = await _db.ExamAssignments
            .FirstOrDefaultAsync(ea => ea.ExaminationId == id && ea.StudentId == studentId)
            ?? throw new NotFoundException($"Student '{studentId}' is not assigned to examination '{id}'.");

        _db.ExamAssignments.Remove(assignment);
        await _db.SaveChangesAsync();
    }

    public async Task<IReadOnlyList<ExaminationSummaryDto>> GetAssignedForStudentAsync(Guid studentId)
    {
        return await _db.ExamAssignments
            .AsNoTracking()
            .Where(ea => ea.StudentId == studentId && ea.Examination.IsPublished)
            .OrderBy(ea => ea.Examination.StartsAtUtc ?? ea.Examination.CreatedAtUtc)
            .Select(ea => new ExaminationSummaryDto
            {
                Id = ea.Examination.Id,
                Title = ea.Examination.Title,
                SubjectId = ea.Examination.SubjectId,
                SubjectName = ea.Examination.Subject.Name,
                DurationMinutes = ea.Examination.DurationMinutes,
                TotalMarks = ea.Examination.TotalMarks,
                PassingMarks = ea.Examination.PassingMarks,
                StartsAtUtc = ea.Examination.StartsAtUtc,
                EndsAtUtc = ea.Examination.EndsAtUtc,
                IsPublished = ea.Examination.IsPublished,
                RequireCameraMonitoring = ea.Examination.RequireCameraMonitoring,
                QuestionCount = ea.Examination.ExamQuestions.Count,
                AssignedStudentCount = ea.Examination.ExamAssignments.Count,
                CreatedByUserId = ea.Examination.CreatedByUserId,
                CreatedAtUtc = ea.Examination.CreatedAtUtc
            })
            .ToListAsync();
    }

    public async Task<StudentExamPaperDto> GetStudentExamPaperAsync(Guid id, Guid studentId)
    {
        var assignment = await _db.ExamAssignments
            .AsNoTracking()
            .Include(ea => ea.Examination)
                .ThenInclude(e => e.Subject)
            .Include(ea => ea.Examination)
                .ThenInclude(e => e.ExamQuestions)
                    .ThenInclude(eq => eq.Question)
            .FirstOrDefaultAsync(ea => ea.ExaminationId == id && ea.StudentId == studentId)
            ?? throw new ForbiddenException("You are not assigned to this examination.");

        var exam = assignment.Examination;
        if (!exam.IsPublished)
        {
            throw new NotFoundException("This examination is not published.");
        }

        // Map strictly to StudentQuestionDto so CorrectOption is never exposed.
        var questions = exam.ExamQuestions
            .OrderBy(eq => eq.QuestionOrder)
            .Select(eq => new StudentQuestionDto
            {
                Id = eq.Question.Id,
                QuestionOrder = eq.QuestionOrder,
                Prompt = eq.Question.Prompt,
                OptionA = eq.Question.OptionA,
                OptionB = eq.Question.OptionB,
                OptionC = eq.Question.OptionC,
                OptionD = eq.Question.OptionD,
                Marks = eq.Question.Marks,
                Difficulty = eq.Question.Difficulty
            })
            .ToList();

        return new StudentExamPaperDto
        {
            Id = exam.Id,
            Title = exam.Title,
            Description = exam.Description,
            SubjectName = exam.Subject.Name,
            DurationMinutes = exam.DurationMinutes,
            TotalMarks = exam.TotalMarks,
            PassingMarks = exam.PassingMarks,
            StartsAtUtc = exam.StartsAtUtc,
            EndsAtUtc = exam.EndsAtUtc,
            RequireCameraMonitoring = exam.RequireCameraMonitoring,
            Questions = questions
        };
    }

    public async Task<IReadOnlyList<UserSummaryDto>> GetActiveStudentsAsync()
    {
        return await _db.Users
            .AsNoTracking()
            .Where(u => u.IsActive && u.Role == UserRole.Student)
            .OrderBy(u => u.FullName)
            .Select(u => new UserSummaryDto
            {
                Id = u.Id,
                FullName = u.FullName,
                Email = u.Email,
                Role = u.Role.ToString()
            })
            .ToListAsync();
    }

    private async Task<Examination?> LoadExaminationDetailAsync(Guid id)
    {
        return await _db.Examinations
            .AsNoTracking()
            .Include(e => e.Subject)
            .Include(e => e.ExamQuestions)
                .ThenInclude(eq => eq.Question)
            .Include(e => e.ExamAssignments)
                .ThenInclude(ea => ea.Student)
            .FirstOrDefaultAsync(e => e.Id == id);
    }

    private async Task<List<Question>> ResolveAndValidateQuestionsAsync(
        IReadOnlyList<Guid> requestedIds,
        Guid subjectId,
        Guid currentUserId,
        UserRole currentRole)
    {
        var distinctIds = requestedIds.Distinct().ToList();
        if (distinctIds.Count == 0)
        {
            return new List<Question>();
        }

        var questions = await _db.Questions
            .AsNoTracking()
            .Where(q => distinctIds.Contains(q.Id))
            .ToListAsync();

        if (questions.Count != distinctIds.Count)
        {
            var foundIds = questions.Select(q => q.Id).ToHashSet();
            var missing = distinctIds.Where(id => !foundIds.Contains(id));
            throw new NotFoundException($"Questions not found: {string.Join(", ", missing)}");
        }

        if (questions.Any(q => q.SubjectId != subjectId))
        {
            throw new BadRequestException("All selected questions must belong to the examination's subject.");
        }

        if (currentRole != UserRole.Admin && questions.Any(q => q.CreatedByUserId != currentUserId))
        {
            throw new ForbiddenException("You can only include questions that you created.");
        }

        var byId = questions.ToDictionary(q => q.Id);
        return distinctIds.Select(id => byId[id]).ToList();
    }

    private async Task ValidateStudentsExistAsync(IReadOnlyList<Guid> studentIds)
    {
        var users = await _db.Users
            .AsNoTracking()
            .Where(u => studentIds.Contains(u.Id))
            .Select(u => new { u.Id, u.Role, u.IsActive })
            .ToListAsync();

        if (users.Count != studentIds.Count)
        {
            var found = users.Select(u => u.Id).ToHashSet();
            var missing = studentIds.Where(id => !found.Contains(id));
            throw new BadRequestException($"Student user(s) not found: {string.Join(", ", missing)}");
        }

        var invalidUsers = users
            .Where(u => !u.IsActive || u.Role != UserRole.Student)
            .Select(u => u.Id)
            .ToList();

        if (invalidUsers.Count > 0)
        {
            throw new BadRequestException(
                $"Only active Student accounts can be assigned to examinations. Invalid user(s): {string.Join(", ", invalidUsers)}");
        }
    }

    private static int CalculateAndValidateMarks(
        IReadOnlyList<Question> questions,
        int? requestedTotalMarks,
        int passingMarks,
        bool isPublished)
    {
        if (isPublished && questions.Count == 0)
        {
            throw new BadRequestException("Cannot publish an examination with zero questions.");
        }

        var calculatedTotal = questions.Sum(q => q.Marks);

        if (requestedTotalMarks.HasValue && requestedTotalMarks.Value != calculatedTotal)
        {
            throw new BadRequestException(
                $"TotalMarks ({requestedTotalMarks.Value}) must equal the sum of selected question marks ({calculatedTotal}).");
        }

        if (passingMarks > calculatedTotal)
        {
            throw new BadRequestException(
                $"PassingMarks ({passingMarks}) cannot exceed TotalMarks ({calculatedTotal}).");
        }

        return calculatedTotal;
    }

    private static void ValidateSchedule(DateTime? startsAtUtc, DateTime? endsAtUtc)
    {
        if (startsAtUtc.HasValue && endsAtUtc.HasValue && endsAtUtc.Value <= startsAtUtc.Value)
        {
            throw new BadRequestException("EndsAtUtc must be later than StartsAtUtc.");
        }
    }

    private static void EnsureCanManage(Examination exam, Guid currentUserId, UserRole currentRole)
    {
        if (currentRole != UserRole.Admin && exam.CreatedByUserId != currentUserId)
        {
            throw new ForbiddenException("You do not have permission to access or modify this examination.");
        }
    }

    private static ExaminationDetailDto MapToDetailDto(Examination exam)
    {
        return new ExaminationDetailDto
        {
            Id = exam.Id,
            Title = exam.Title,
            Description = exam.Description,
            SubjectId = exam.SubjectId,
            SubjectName = exam.Subject.Name,
            DurationMinutes = exam.DurationMinutes,
            TotalMarks = exam.TotalMarks,
            PassingMarks = exam.PassingMarks,
            StartsAtUtc = exam.StartsAtUtc,
            EndsAtUtc = exam.EndsAtUtc,
            IsPublished = exam.IsPublished,
            RequireCameraMonitoring = exam.RequireCameraMonitoring,
            CreatedByUserId = exam.CreatedByUserId,
            CreatedAtUtc = exam.CreatedAtUtc,
            Questions = exam.ExamQuestions
                .OrderBy(eq => eq.QuestionOrder)
                .Select(eq => new ExamQuestionDetailDto
                {
                    QuestionOrder = eq.QuestionOrder,
                    Question = new QuestionResponseDto
                    {
                        Id = eq.Question.Id,
                        SubjectId = eq.Question.SubjectId,
                        SubjectName = exam.Subject.Name,
                        Prompt = eq.Question.Prompt,
                        OptionA = eq.Question.OptionA,
                        OptionB = eq.Question.OptionB,
                        OptionC = eq.Question.OptionC,
                        OptionD = eq.Question.OptionD,
                        CorrectOption = eq.Question.CorrectOption,
                        Marks = eq.Question.Marks,
                        Difficulty = eq.Question.Difficulty,
                        CreatedByUserId = eq.Question.CreatedByUserId,
                        CreatedAtUtc = eq.Question.CreatedAtUtc
                    }
                })
                .ToList(),
            AssignedStudents = exam.ExamAssignments
                .OrderBy(ea => ea.Student.FullName)
                .Select(ea => new ExamAssignmentDto
                {
                    Id = ea.Id,
                    StudentId = ea.StudentId,
                    StudentName = ea.Student.FullName,
                    StudentEmail = ea.Student.Email,
                    Status = ea.Status,
                    AssignedAtUtc = ea.AssignedAtUtc
                })
                .ToList()
        };
    }
}
