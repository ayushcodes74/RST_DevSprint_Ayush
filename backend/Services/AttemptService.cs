using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs.Attempts;
using ExamSphere.Api.DTOs.Questions;
using ExamSphere.Api.Exceptions;
using ExamSphere.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

public class AttemptService : IAttemptService
{
    private readonly AppDbContext _db;

    public AttemptService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<ExamAttemptDto> StartAttemptAsync(Guid examinationId, Guid studentId)
    {
        var assignment = await _db.ExamAssignments
            .Include(ea => ea.Examination)
                .ThenInclude(e => e.Subject)
            .Include(ea => ea.Examination)
                .ThenInclude(e => e.ExamQuestions)
                    .ThenInclude(eq => eq.Question)
            .FirstOrDefaultAsync(ea => ea.ExaminationId == examinationId && ea.StudentId == studentId)
            ?? throw new ForbiddenException("You are not assigned to this examination.");

        var exam = assignment.Examination;
        if (!exam.IsPublished)
        {
            throw new BadRequestException("This examination is not published.");
        }

        var now = DateTime.UtcNow;
        if (exam.StartsAtUtc.HasValue && now < exam.StartsAtUtc.Value)
        {
            throw new BadRequestException("This examination has not started yet.");
        }

        if (exam.EndsAtUtc.HasValue && now >= exam.EndsAtUtc.Value)
        {
            throw new BadRequestException("This examination's availability window has ended.");
        }

        var existingAttempt = await _db.ExamAttempts
            .FirstOrDefaultAsync(a => a.ExaminationId == examinationId && a.StudentId == studentId);

        if (existingAttempt is not null)
        {
            if (existingAttempt.Status == AttemptStatus.InProgress && IsDeadlinePassed(existingAttempt, now))
            {
                await FinalizeAndEvaluateInternalAsync(existingAttempt.Id, AttemptStatus.AutoSubmitted, now);
                throw new ConflictException("Your previous attempt deadline passed and it has been automatically submitted.");
            }

            throw new ConflictException(existingAttempt.Status == AttemptStatus.InProgress
                ? "An active attempt already exists for this examination."
                : "You have already completed this examination.");
        }

        var deadlineUtc = ComputeDeadlineUtc(now, exam.DurationMinutes, exam.EndsAtUtc);

        var attempt = new ExamAttempt
        {
            ExamAssignmentId = assignment.Id,
            ExaminationId = exam.Id,
            StudentId = studentId,
            Status = AttemptStatus.InProgress,
            StartedAtUtc = now,
            DeadlineUtc = deadlineUtc
        };

        assignment.Status = AssignmentStatus.InProgress;
        assignment.StartedAtUtc ??= now;

        _db.ExamAttempts.Add(attempt);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            throw new ConflictException("An attempt already exists for this examination.");
        }

        return await BuildAttemptDtoAsync(attempt.Id, studentId);
    }

    public async Task<ExamAttemptDto> GetActiveAttemptByExamAsync(Guid examinationId, Guid studentId)
    {
        var attempt = await _db.ExamAttempts
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.ExaminationId == examinationId && a.StudentId == studentId)
            ?? throw new NotFoundException("No attempt found for this examination.");

        return await GetAttemptAsync(attempt.Id, studentId);
    }

    public async Task<ExamAttemptDto> GetAttemptAsync(Guid attemptId, Guid studentId)
    {
        var attempt = await _db.ExamAttempts
            .FirstOrDefaultAsync(a => a.Id == attemptId)
            ?? throw new NotFoundException($"Attempt '{attemptId}' was not found.");

        EnsureAttemptOwner(attempt, studentId);

        var now = DateTime.UtcNow;
        if (attempt.Status == AttemptStatus.InProgress && IsDeadlinePassed(attempt, now))
        {
            await FinalizeAndEvaluateInternalAsync(attempt.Id, AttemptStatus.AutoSubmitted, now);
        }

        return await BuildAttemptDtoAsync(attempt.Id, studentId);
    }

    public async Task<SavedAnswerDto> SaveAnswerAsync(
        Guid attemptId,
        SaveAnswerRequestDto request,
        Guid studentId)
    {
        var attempt = await _db.ExamAttempts
            .FirstOrDefaultAsync(a => a.Id == attemptId)
            ?? throw new NotFoundException($"Attempt '{attemptId}' was not found.");

        EnsureAttemptOwner(attempt, studentId);

        var now = DateTime.UtcNow;
        if (attempt.Status == AttemptStatus.InProgress && IsDeadlinePassed(attempt, now))
        {
            await FinalizeAndEvaluateInternalAsync(attempt.Id, AttemptStatus.AutoSubmitted, now);
            throw new BadRequestException("The attempt deadline has passed. Your attempt has been automatically submitted.");
        }

        if (attempt.Status != AttemptStatus.InProgress)
        {
            throw new BadRequestException("Cannot save answers for an attempt that has already been submitted.");
        }

        var questionInExam = await _db.ExamQuestions
            .AsNoTracking()
            .AnyAsync(eq => eq.ExaminationId == attempt.ExaminationId && eq.QuestionId == request.QuestionId);

        if (!questionInExam)
        {
            throw new BadRequestException("The specified question does not belong to this examination.");
        }

        var existingAnswer = await _db.StudentAnswers
            .FirstOrDefaultAsync(sa => sa.ExamAttemptId == attemptId && sa.QuestionId == request.QuestionId);

        if (existingAnswer is null)
        {
            existingAnswer = new StudentAnswer
            {
                ExamAttemptId = attemptId,
                QuestionId = request.QuestionId,
                SelectedOption = request.SelectedOption,
                UpdatedAtUtc = now
            };
            _db.StudentAnswers.Add(existingAnswer);
        }
        else
        {
            existingAnswer.SelectedOption = request.SelectedOption;
            existingAnswer.UpdatedAtUtc = now;
        }

        await _db.SaveChangesAsync();

        return new SavedAnswerDto
        {
            QuestionId = existingAnswer.QuestionId,
            SelectedOption = existingAnswer.SelectedOption,
            UpdatedAtUtc = existingAnswer.UpdatedAtUtc
        };
    }

    public async Task<IReadOnlyList<SavedAnswerDto>> GetSavedAnswersAsync(Guid attemptId, Guid studentId)
    {
        var attempt = await _db.ExamAttempts
            .FirstOrDefaultAsync(a => a.Id == attemptId)
            ?? throw new NotFoundException($"Attempt '{attemptId}' was not found.");

        EnsureAttemptOwner(attempt, studentId);

        var now = DateTime.UtcNow;
        if (attempt.Status == AttemptStatus.InProgress && IsDeadlinePassed(attempt, now))
        {
            await FinalizeAndEvaluateInternalAsync(attempt.Id, AttemptStatus.AutoSubmitted, now);
        }

        return await _db.StudentAnswers
            .AsNoTracking()
            .Where(sa => sa.ExamAttemptId == attemptId)
            .OrderBy(sa => sa.UpdatedAtUtc)
            .Select(sa => new SavedAnswerDto
            {
                QuestionId = sa.QuestionId,
                SelectedOption = sa.SelectedOption,
                UpdatedAtUtc = sa.UpdatedAtUtc
            })
            .ToListAsync();
    }

    public async Task<AttemptResultDto> SubmitAttemptAsync(Guid attemptId, Guid studentId)
    {
        var attempt = await _db.ExamAttempts
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == attemptId)
            ?? throw new NotFoundException($"Attempt '{attemptId}' was not found.");

        EnsureAttemptOwner(attempt, studentId);

        var now = DateTime.UtcNow;
        var targetStatus = IsDeadlinePassed(attempt, now)
            ? AttemptStatus.AutoSubmitted
            : AttemptStatus.Submitted;

        return await FinalizeAndEvaluateInternalAsync(attemptId, targetStatus, now);
    }

    public async Task<AttemptResultDto> GetAttemptResultAsync(Guid attemptId, Guid studentId)
    {
        var attempt = await _db.ExamAttempts
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == attemptId)
            ?? throw new NotFoundException($"Attempt '{attemptId}' was not found.");

        EnsureAttemptOwner(attempt, studentId);

        var now = DateTime.UtcNow;
        if (attempt.Status == AttemptStatus.InProgress)
        {
            if (IsDeadlinePassed(attempt, now))
            {
                return await FinalizeAndEvaluateInternalAsync(attempt.Id, AttemptStatus.AutoSubmitted, now);
            }

            throw new BadRequestException("This attempt is still in progress and has not been submitted yet.");
        }

        return await LoadAttemptResultDtoAsync(attempt.Id);
    }

    public async Task<IReadOnlyList<AttemptResultDto>> GetMyResultsAsync(Guid studentId)
    {
        var now = DateTime.UtcNow;

        var expiredIds = await _db.ExamAttempts
            .Where(a => a.StudentId == studentId
                        && a.Status == AttemptStatus.InProgress
                        && a.DeadlineUtc.HasValue
                        && a.DeadlineUtc.Value <= now)
            .Select(a => a.Id)
            .ToListAsync();

        foreach (var expiredId in expiredIds)
        {
            await FinalizeAndEvaluateInternalAsync(expiredId, AttemptStatus.AutoSubmitted, now);
        }

        return await _db.ExamAttempts
            .AsNoTracking()
            .Where(a => a.StudentId == studentId && a.Status != AttemptStatus.InProgress)
            .OrderByDescending(a => a.SubmittedAtUtc)
            .Select(a => new AttemptResultDto
            {
                AttemptId = a.Id,
                ExaminationId = a.ExaminationId,
                ExaminationTitle = a.Examination.Title,
                SubjectName = a.Examination.Subject.Name,
                Status = a.Status,
                StartedAtUtc = a.StartedAtUtc,
                DeadlineUtc = a.DeadlineUtc,
                SubmittedAtUtc = a.SubmittedAtUtc!.Value,
                EvaluatedAtUtc = a.EvaluatedAtUtc!.Value,
                ObtainedMarks = a.ObtainedMarks ?? 0,
                TotalMarks = a.Examination.TotalMarks,
                PassingMarks = a.Examination.PassingMarks,
                Percentage = a.Examination.TotalMarks > 0
                    ? Math.Round((double)(a.ObtainedMarks ?? 0) / a.Examination.TotalMarks * 100, 1)
                    : 0,
                IsPassed = a.IsPassed ?? false
            })
            .ToListAsync();
    }

    public async Task<IReadOnlyList<ExamResultSummaryDto>> GetExaminationResultsAsync(
        Guid examinationId,
        Guid currentUserId,
        UserRole currentRole)
    {
        var exam = await _db.Examinations
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == examinationId)
            ?? throw new NotFoundException($"Examination '{examinationId}' was not found.");

        if (currentRole != UserRole.Admin && exam.CreatedByUserId != currentUserId)
        {
            throw new ForbiddenException("You do not have permission to view results for this examination.");
        }

        // Auto-finalize any abandoned/expired InProgress attempts before reporting results.
        var now = DateTime.UtcNow;
        var expiredIds = await _db.ExamAttempts
            .Where(a => a.ExaminationId == examinationId
                        && a.Status == AttemptStatus.InProgress
                        && a.DeadlineUtc.HasValue
                        && a.DeadlineUtc.Value <= now)
            .Select(a => a.Id)
            .ToListAsync();

        foreach (var expiredId in expiredIds)
        {
            await FinalizeAndEvaluateInternalAsync(expiredId, AttemptStatus.AutoSubmitted, now);
        }

        return await _db.ExamAttempts
            .AsNoTracking()
            .Where(a => a.ExaminationId == examinationId && a.Status != AttemptStatus.InProgress)
            .OrderByDescending(a => a.SubmittedAtUtc)
            .Select(a => new ExamResultSummaryDto
            {
                AttemptId = a.Id,
                ExaminationId = a.ExaminationId,
                StudentId = a.StudentId,
                StudentName = a.Student.FullName,
                StudentEmail = a.Student.Email,
                Status = a.Status,
                StartedAtUtc = a.StartedAtUtc,
                SubmittedAtUtc = a.SubmittedAtUtc!.Value,
                EvaluatedAtUtc = a.EvaluatedAtUtc!.Value,
                ObtainedMarks = a.ObtainedMarks ?? 0,
                TotalMarks = exam.TotalMarks,
                PassingMarks = exam.PassingMarks,
                Percentage = exam.TotalMarks > 0
                    ? Math.Round((double)(a.ObtainedMarks ?? 0) / exam.TotalMarks * 100, 1)
                    : 0,
                IsPassed = a.IsPassed ?? false
            })
            .ToListAsync();
    }

    public async Task<int> FinalizeExpiredAttemptsAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var expiredIds = await _db.ExamAttempts
            .Where(a => a.Status == AttemptStatus.InProgress
                        && ((a.DeadlineUtc.HasValue && a.DeadlineUtc.Value <= now)
                            || (a.Examination.EndsAtUtc.HasValue && a.Examination.EndsAtUtc.Value <= now)))
            .Select(a => a.Id)
            .ToListAsync(cancellationToken);

        foreach (var attemptId in expiredIds)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                break;
            }

            await FinalizeAndEvaluateInternalAsync(attemptId, AttemptStatus.AutoSubmitted, now);
        }

        return expiredIds.Count;
    }

    private async Task<AttemptResultDto> FinalizeAndEvaluateInternalAsync(
        Guid attemptId,
        AttemptStatus targetStatus,
        DateTime now)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync();

        var attempt = await _db.ExamAttempts
            .Include(a => a.ExamAssignment)
            .Include(a => a.Examination)
                .ThenInclude(e => e.Subject)
            .Include(a => a.Examination)
                .ThenInclude(e => e.ExamQuestions)
                    .ThenInclude(eq => eq.Question)
            .Include(a => a.Answers)
            .FirstOrDefaultAsync(a => a.Id == attemptId)
            ?? throw new NotFoundException($"Attempt '{attemptId}' was not found.");

        // Idempotent guard: never score or overwrite a previously finalized attempt.
        if (attempt.Status != AttemptStatus.InProgress || attempt.EvaluatedAtUtc.HasValue)
        {
            await transaction.CommitAsync();
            return MapToAttemptResultDto(attempt);
        }

        var effectiveSubmissionTime = targetStatus == AttemptStatus.AutoSubmitted && attempt.DeadlineUtc.HasValue
            ? attempt.DeadlineUtc.Value
            : now;

        var answerByQuestionId = attempt.Answers.ToDictionary(a => a.QuestionId, a => a.SelectedOption);

        var obtainedMarks = 0;
        foreach (var examQuestion in attempt.Examination.ExamQuestions)
        {
            if (answerByQuestionId.TryGetValue(examQuestion.QuestionId, out var selectedOption)
                && selectedOption == examQuestion.Question.CorrectOption)
            {
                obtainedMarks += examQuestion.Question.Marks;
            }
        }

        attempt.Status = targetStatus;
        attempt.SubmittedAtUtc = effectiveSubmissionTime;
        attempt.EvaluatedAtUtc = now;
        attempt.ObtainedMarks = obtainedMarks;
        attempt.IsPassed = obtainedMarks >= attempt.Examination.PassingMarks;

        attempt.ExamAssignment.Status = AssignmentStatus.Evaluated;
        attempt.ExamAssignment.SubmittedAtUtc = effectiveSubmissionTime;
        attempt.ExamAssignment.Score = obtainedMarks;

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        return MapToAttemptResultDto(attempt);
    }

    private async Task<ExamAttemptDto> BuildAttemptDtoAsync(Guid attemptId, Guid studentId)
    {
        var attempt = await _db.ExamAttempts
            .AsNoTracking()
            .Include(a => a.Examination)
                .ThenInclude(e => e.Subject)
            .Include(a => a.Examination)
                .ThenInclude(e => e.ExamQuestions)
                    .ThenInclude(eq => eq.Question)
            .Include(a => a.Answers)
            .FirstOrDefaultAsync(a => a.Id == attemptId && a.StudentId == studentId)
            ?? throw new NotFoundException($"Attempt '{attemptId}' was not found.");

        var questions = attempt.Examination.ExamQuestions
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

        var savedAnswers = attempt.Answers
            .OrderBy(sa => sa.UpdatedAtUtc)
            .Select(sa => new SavedAnswerDto
            {
                QuestionId = sa.QuestionId,
                SelectedOption = sa.SelectedOption,
                UpdatedAtUtc = sa.UpdatedAtUtc
            })
            .ToList();

        return new ExamAttemptDto
        {
            Id = attempt.Id,
            ExaminationId = attempt.ExaminationId,
            ExaminationTitle = attempt.Examination.Title,
            SubjectName = attempt.Examination.Subject.Name,
            Status = attempt.Status,
            StartedAtUtc = attempt.StartedAtUtc,
            DeadlineUtc = attempt.DeadlineUtc,
            SubmittedAtUtc = attempt.SubmittedAtUtc,
            DurationMinutes = attempt.Examination.DurationMinutes,
            TotalMarks = attempt.Examination.TotalMarks,
            PassingMarks = attempt.Examination.PassingMarks,
            RequireCameraMonitoring = attempt.Examination.RequireCameraMonitoring,
            Questions = questions,
            SavedAnswers = savedAnswers
        };
    }

    private async Task<AttemptResultDto> LoadAttemptResultDtoAsync(Guid attemptId)
    {
        var attempt = await _db.ExamAttempts
            .AsNoTracking()
            .Include(a => a.Examination)
                .ThenInclude(e => e.Subject)
            .FirstOrDefaultAsync(a => a.Id == attemptId)
            ?? throw new NotFoundException($"Attempt '{attemptId}' was not found.");

        return MapToAttemptResultDto(attempt);
    }

    private static AttemptResultDto MapToAttemptResultDto(ExamAttempt attempt) => new()
    {
        AttemptId = attempt.Id,
        ExaminationId = attempt.ExaminationId,
        ExaminationTitle = attempt.Examination.Title,
        SubjectName = attempt.Examination.Subject.Name,
        Status = attempt.Status,
        StartedAtUtc = attempt.StartedAtUtc,
        DeadlineUtc = attempt.DeadlineUtc,
        SubmittedAtUtc = attempt.SubmittedAtUtc!.Value,
        EvaluatedAtUtc = attempt.EvaluatedAtUtc!.Value,
        ObtainedMarks = attempt.ObtainedMarks ?? 0,
        TotalMarks = attempt.Examination.TotalMarks,
        PassingMarks = attempt.Examination.PassingMarks,
        Percentage = ComputePercentage(attempt.ObtainedMarks ?? 0, attempt.Examination.TotalMarks),
        IsPassed = attempt.IsPassed ?? false
    };

    private static double ComputePercentage(int obtainedMarks, int totalMarks)
    {
        return totalMarks > 0 ? Math.Round((double)obtainedMarks / totalMarks * 100, 1) : 0;
    }

    private static DateTime? ComputeDeadlineUtc(DateTime startedAtUtc, int? durationMinutes, DateTime? endsAtUtc)
    {
        DateTime? durationDeadline = durationMinutes.HasValue
            ? startedAtUtc.AddMinutes(durationMinutes.Value)
            : null;

        if (durationDeadline.HasValue && endsAtUtc.HasValue)
        {
            return durationDeadline.Value <= endsAtUtc.Value ? durationDeadline.Value : endsAtUtc.Value;
        }

        return durationDeadline ?? endsAtUtc;
    }

    private static bool IsDeadlinePassed(ExamAttempt attempt, DateTime now)
    {
        return attempt.DeadlineUtc.HasValue && now >= attempt.DeadlineUtc.Value;
    }

    private static void EnsureAttemptOwner(ExamAttempt attempt, Guid studentId)
    {
        if (attempt.StudentId != studentId)
        {
            throw new ForbiddenException("You do not have permission to access this exam attempt.");
        }
    }
}
