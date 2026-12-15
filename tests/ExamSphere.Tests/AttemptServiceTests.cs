using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs.Attempts;
using ExamSphere.Api.DTOs.Examinations;
using ExamSphere.Api.DTOs.Questions;
using ExamSphere.Api.Exceptions;
using ExamSphere.Api.Models;
using ExamSphere.Api.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace ExamSphere.Tests;

public class AttemptServiceTests
{
    private static (AppDbContext Db, SqliteConnection Connection) CreateSqliteDb()
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;

        var db = new AppDbContext(options);
        db.Database.EnsureCreated();
        return (db, connection);
    }

    private static async Task<SeedData> SeedScenarioAsync(AppDbContext db, int? durationMinutes = 60, DateTime? startsAtUtc = null, DateTime? endsAtUtc = null)
    {
        var examiner1 = new User
        {
            FullName = "Examiner One",
            Email = "examiner1@examsphere.local",
            PasswordHash = "hash",
            Role = UserRole.Examiner
        };
        var examiner2 = new User
        {
            FullName = "Examiner Two",
            Email = "examiner2@examsphere.local",
            PasswordHash = "hash",
            Role = UserRole.Examiner
        };
        var admin = new User
        {
            FullName = "Admin User",
            Email = "admin@examsphere.local",
            PasswordHash = "hash",
            Role = UserRole.Admin
        };
        var student1 = new User
        {
            FullName = "Student One",
            Email = "student1@examsphere.local",
            PasswordHash = "hash",
            Role = UserRole.Student
        };
        var student2 = new User
        {
            FullName = "Student Two",
            Email = "student2@examsphere.local",
            PasswordHash = "hash",
            Role = UserRole.Student
        };

        var subject = new Subject
        {
            Name = "Computer Science",
            Code = "CS101"
        };

        var q1 = new Question
        {
            Subject = subject,
            Prompt = "What is 2 + 2?",
            OptionA = "3",
            OptionB = "4",
            OptionC = "5",
            OptionD = "6",
            CorrectOption = McqOption.B,
            Marks = 5,
            Difficulty = DifficultyLevel.Easy,
            CreatedByUser = examiner1
        };

        var q2 = new Question
        {
            Subject = subject,
            Prompt = "Which protocol is stateless?",
            OptionA = "HTTP",
            OptionB = "TCP",
            OptionC = "SSH",
            OptionD = "FTP",
            CorrectOption = McqOption.A,
            Marks = 5,
            Difficulty = DifficultyLevel.Medium,
            CreatedByUser = examiner1
        };

        var exam = new Examination
        {
            Title = "Midterm Exam",
            Subject = subject,
            CreatedByUser = examiner1,
            DurationMinutes = durationMinutes,
            TotalMarks = 10,
            PassingMarks = 5,
            StartsAtUtc = startsAtUtc,
            EndsAtUtc = endsAtUtc,
            IsPublished = true
        };

        exam.ExamQuestions.Add(new ExamQuestion { Question = q1, QuestionOrder = 1 });
        exam.ExamQuestions.Add(new ExamQuestion { Question = q2, QuestionOrder = 2 });
        exam.ExamAssignments.Add(new ExamAssignment { Student = student1, Status = AssignmentStatus.Assigned });

        db.Users.AddRange(examiner1, examiner2, admin, student1, student2);
        db.Subjects.Add(subject);
        db.Questions.AddRange(q1, q2);
        db.Examinations.Add(exam);

        await db.SaveChangesAsync();

        return new SeedData(examiner1, examiner2, admin, student1, student2, exam, q1, q2);
    }

    [Fact]
    public async Task StartAttempt_ThrowsForbidden_WhenStudentNotAssigned()
    {
        var (db, conn) = CreateSqliteDb();
        await using var _ = conn;
        await using var __ = db;

        var seed = await SeedScenarioAsync(db);
        var service = new AttemptService(db);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.StartAttemptAsync(seed.Exam.Id, seed.Student2.Id));
    }

    [Fact]
    public async Task StartAttempt_ThrowsConflict_WhenActiveAttemptAlreadyExists()
    {
        var (db, conn) = CreateSqliteDb();
        await using var _ = conn;
        await using var __ = db;

        var seed = await SeedScenarioAsync(db);
        var service = new AttemptService(db);

        var attempt = await service.StartAttemptAsync(seed.Exam.Id, seed.Student1.Id);
        Assert.Equal(AttemptStatus.InProgress, attempt.Status);
        Assert.Equal(2, attempt.Questions.Count);

        await Assert.ThrowsAsync<ConflictException>(() =>
            service.StartAttemptAsync(seed.Exam.Id, seed.Student1.Id));
    }

    [Fact]
    public async Task StudentDtos_NeverExposeCorrectOption_AndOwnershipIsEnforced()
    {
        // Verify compile-time DTO contracts never include CorrectOption
        Assert.Null(typeof(StudentQuestionDto).GetProperty("CorrectOption"));
        Assert.Null(typeof(ExamAttemptDto).GetProperty("CorrectOption"));
        Assert.Null(typeof(SavedAnswerDto).GetProperty("CorrectOption"));
        Assert.Null(typeof(AttemptResultDto).GetProperty("CorrectOption"));
        Assert.Null(typeof(StudentExamPaperDto).GetProperty("CorrectOption"));

        var (db, conn) = CreateSqliteDb();
        await using var _ = conn;
        await using var __ = db;

        var seed = await SeedScenarioAsync(db);
        var service = new AttemptService(db);

        var attempt = await service.StartAttemptAsync(seed.Exam.Id, seed.Student1.Id);

        // Another student cannot access or save answers on Student1's attempt
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.GetAttemptAsync(attempt.Id, seed.Student2.Id));

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.SaveAnswerAsync(attempt.Id, new SaveAnswerRequestDto
            {
                QuestionId = seed.Q1.Id,
                SelectedOption = McqOption.B
            }, seed.Student2.Id));
    }

    [Fact]
    public async Task SaveAnswer_AutoFinalizesAndRejects_WhenDeadlinePassed()
    {
        var (db, conn) = CreateSqliteDb();
        await using var _ = conn;
        await using var __ = db;

        var seed = await SeedScenarioAsync(db);
        var service = new AttemptService(db);

        var attemptDto = await service.StartAttemptAsync(seed.Exam.Id, seed.Student1.Id);

        // Save one correct answer before expiry
        await service.SaveAnswerAsync(attemptDto.Id, new SaveAnswerRequestDto
        {
            QuestionId = seed.Q1.Id,
            SelectedOption = McqOption.B
        }, seed.Student1.Id);

        // Simulate deadline having passed in the database
        var attemptRow = await db.ExamAttempts.FirstAsync(a => a.Id == attemptDto.Id);
        attemptRow.DeadlineUtc = DateTime.UtcNow.AddMinutes(-1);
        await db.SaveChangesAsync();

        // Attempting to save another answer after deadline auto-finalizes and rejects
        await Assert.ThrowsAsync<BadRequestException>(() =>
            service.SaveAnswerAsync(attemptDto.Id, new SaveAnswerRequestDto
            {
                QuestionId = seed.Q2.Id,
                SelectedOption = McqOption.A
            }, seed.Student1.Id));

        var result = await service.GetAttemptResultAsync(attemptDto.Id, seed.Student1.Id);
        Assert.Equal(AttemptStatus.AutoSubmitted, result.Status);
        Assert.Equal(5, result.ObtainedMarks);
        Assert.True(result.IsPassed);
    }

    [Fact]
    public async Task SubmitAttempt_EvaluatesCorrectly_AndIsIdempotent()
    {
        var (db, conn) = CreateSqliteDb();
        await using var _ = conn;
        await using var __ = db;

        var seed = await SeedScenarioAsync(db);
        var service = new AttemptService(db);

        var attempt = await service.StartAttemptAsync(seed.Exam.Id, seed.Student1.Id);

        // Answer Q1 correctly (B, 5 marks) and Q2 incorrectly (C, 0 marks), then update Q2 to A (5 marks)
        await service.SaveAnswerAsync(attempt.Id, new SaveAnswerRequestDto
        {
            QuestionId = seed.Q1.Id,
            SelectedOption = McqOption.B
        }, seed.Student1.Id);

        await service.SaveAnswerAsync(attempt.Id, new SaveAnswerRequestDto
        {
            QuestionId = seed.Q2.Id,
            SelectedOption = McqOption.C
        }, seed.Student1.Id);

        await service.SaveAnswerAsync(attempt.Id, new SaveAnswerRequestDto
        {
            QuestionId = seed.Q2.Id,
            SelectedOption = McqOption.A
        }, seed.Student1.Id);

        var firstSubmit = await service.SubmitAttemptAsync(attempt.Id, seed.Student1.Id);
        var secondSubmit = await service.SubmitAttemptAsync(attempt.Id, seed.Student1.Id);

        Assert.Equal(AttemptStatus.Submitted, firstSubmit.Status);
        Assert.Equal(10, firstSubmit.ObtainedMarks);
        Assert.True(firstSubmit.IsPassed);

        // Idempotent: second submit returns identical marks and evaluation timestamp
        Assert.Equal(firstSubmit.ObtainedMarks, secondSubmit.ObtainedMarks);
        Assert.Equal(firstSubmit.EvaluatedAtUtc, secondSubmit.EvaluatedAtUtc);
    }

    [Fact]
    public async Task GetExaminationResults_EnforcesOwnership_AndAutoFinalizesAbandonedAttempts()
    {
        var (db, conn) = CreateSqliteDb();
        await using var _ = conn;
        await using var __ = db;

        var seed = await SeedScenarioAsync(db);
        var service = new AttemptService(db);

        var attempt = await service.StartAttemptAsync(seed.Exam.Id, seed.Student1.Id);

        // Expire the attempt without the student ever calling submit (abandoned attempt)
        var attemptRow = await db.ExamAttempts.FirstAsync(a => a.Id == attempt.Id);
        attemptRow.DeadlineUtc = DateTime.UtcNow.AddSeconds(-5);
        await db.SaveChangesAsync();

        // Examiner2 (not the creator) cannot view results
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.GetExaminationResultsAsync(seed.Exam.Id, seed.Examiner2.Id, UserRole.Examiner));

        // Examiner1 (creator) sees the auto-finalized abandoned attempt
        var examinerResults = await service.GetExaminationResultsAsync(seed.Exam.Id, seed.Examiner1.Id, UserRole.Examiner);
        Assert.Single(examinerResults);
        Assert.Equal(AttemptStatus.AutoSubmitted, examinerResults[0].Status);
        Assert.Equal(0, examinerResults[0].ObtainedMarks);
        Assert.False(examinerResults[0].IsPassed);

        // Admin can also view results across examinations
        var adminResults = await service.GetExaminationResultsAsync(seed.Exam.Id, seed.Admin.Id, UserRole.Admin);
        Assert.Single(adminResults);
    }

    [Fact]
    public async Task StartAttempt_ThrowsBadRequest_WhenBeforeStartsAtUtc()
    {
        var (db, conn) = CreateSqliteDb();
        await using var _ = conn;
        await using var __ = db;

        var seed = await SeedScenarioAsync(db, startsAtUtc: DateTime.UtcNow.AddMinutes(30));
        var service = new AttemptService(db);

        await Assert.ThrowsAsync<BadRequestException>(() =>
            service.StartAttemptAsync(seed.Exam.Id, seed.Student1.Id));
    }

    [Fact]
    public async Task StartAttempt_ThrowsBadRequest_WhenAtOrAfterEndsAtUtc()
    {
        var (db, conn) = CreateSqliteDb();
        await using var _ = conn;
        await using var __ = db;

        var seed = await SeedScenarioAsync(db, endsAtUtc: DateTime.UtcNow.AddMinutes(-1));
        var service = new AttemptService(db);

        await Assert.ThrowsAsync<BadRequestException>(() =>
            service.StartAttemptAsync(seed.Exam.Id, seed.Student1.Id));
    }

    [Fact]
    public async Task StartAttempt_ThrowsBadRequest_WhenExaminationUnpublished()
    {
        var (db, conn) = CreateSqliteDb();
        await using var _ = conn;
        await using var __ = db;

        var seed = await SeedScenarioAsync(db);
        seed.Exam.IsPublished = false;
        await db.SaveChangesAsync();

        var service = new AttemptService(db);

        await Assert.ThrowsAsync<BadRequestException>(() =>
            service.StartAttemptAsync(seed.Exam.Id, seed.Student1.Id));
    }

    [Fact]
    public async Task StartAttempt_UsesScheduledEndsAtUtc_WhenEarlierThanDurationDeadline()
    {
        var (db, conn) = CreateSqliteDb();
        await using var _ = conn;
        await using var __ = db;

        var scheduledEnd = DateTime.UtcNow.AddMinutes(5);
        var seed = await SeedScenarioAsync(db, durationMinutes: 120, endsAtUtc: scheduledEnd);
        var service = new AttemptService(db);

        var attempt = await service.StartAttemptAsync(seed.Exam.Id, seed.Student1.Id);

        Assert.NotNull(attempt.DeadlineUtc);
        Assert.True(attempt.DeadlineUtc <= scheduledEnd.AddSeconds(1));
    }

    [Fact]
    public async Task SaveAnswer_ThrowsBadRequest_WhenQuestionNotInExamination()
    {
        var (db, conn) = CreateSqliteDb();
        await using var _ = conn;
        await using var __ = db;

        var seed = await SeedScenarioAsync(db);
        var service = new AttemptService(db);
        var attempt = await service.StartAttemptAsync(seed.Exam.Id, seed.Student1.Id);

        await Assert.ThrowsAsync<BadRequestException>(() =>
            service.SaveAnswerAsync(attempt.Id, new SaveAnswerRequestDto
            {
                QuestionId = Guid.NewGuid(),
                SelectedOption = McqOption.A
            }, seed.Student1.Id));
    }

    [Fact]
    public async Task GetAttemptAndSavedAnswers_RestoreSavedState_AfterReconnection()
    {
        var (db, conn) = CreateSqliteDb();
        await using var _ = conn;
        await using var __ = db;

        var seed = await SeedScenarioAsync(db);
        var service = new AttemptService(db);

        var started = await service.StartAttemptAsync(seed.Exam.Id, seed.Student1.Id);
        await service.SaveAnswerAsync(started.Id, new SaveAnswerRequestDto
        {
            QuestionId = seed.Q1.Id,
            SelectedOption = McqOption.B
        }, seed.Student1.Id);

        var resumed = await service.GetActiveAttemptByExamAsync(seed.Exam.Id, seed.Student1.Id);
        Assert.Single(resumed.SavedAnswers);
        Assert.Equal(seed.Q1.Id, resumed.SavedAnswers[0].QuestionId);
        Assert.Equal(McqOption.B, resumed.SavedAnswers[0].SelectedOption);

        var savedList = await service.GetSavedAnswersAsync(started.Id, seed.Student1.Id);
        Assert.Single(savedList);
        Assert.Equal(McqOption.B, savedList[0].SelectedOption);
    }

    [Fact]
    public async Task SubmitAttempt_AwardsZeroForUnansweredQuestions_AndComputesPercentage()
    {
        var (db, conn) = CreateSqliteDb();
        await using var _ = conn;
        await using var __ = db;

        var seed = await SeedScenarioAsync(db);
        var service = new AttemptService(db);

        var attempt = await service.StartAttemptAsync(seed.Exam.Id, seed.Student1.Id);

        // Answer only Q1 correctly (5 marks); leave Q2 unanswered (0 marks)
        await service.SaveAnswerAsync(attempt.Id, new SaveAnswerRequestDto
        {
            QuestionId = seed.Q1.Id,
            SelectedOption = McqOption.B
        }, seed.Student1.Id);

        var result = await service.SubmitAttemptAsync(attempt.Id, seed.Student1.Id);

        Assert.Equal(5, result.ObtainedMarks);
        Assert.Equal(10, result.TotalMarks);
        Assert.Equal(50.0, result.Percentage);
        Assert.True(result.IsPassed);
    }

    [Fact]
    public async Task FinalizeExpiredAttemptsAsync_FinalizesOverdueAttempts_WithoutDuplicates()
    {
        var (db, conn) = CreateSqliteDb();
        await using var _ = conn;
        await using var __ = db;

        var seed = await SeedScenarioAsync(db);
        var service = new AttemptService(db);

        var attempt = await service.StartAttemptAsync(seed.Exam.Id, seed.Student1.Id);
        var row = await db.ExamAttempts.FirstAsync(a => a.Id == attempt.Id);
        row.DeadlineUtc = DateTime.UtcNow.AddSeconds(-10);
        await db.SaveChangesAsync();

        var firstSweep = await service.FinalizeExpiredAttemptsAsync();
        var secondSweep = await service.FinalizeExpiredAttemptsAsync();

        Assert.Equal(1, firstSweep);
        Assert.Equal(0, secondSweep);

        var result = await service.GetAttemptResultAsync(attempt.Id, seed.Student1.Id);
        Assert.Equal(AttemptStatus.AutoSubmitted, result.Status);
        Assert.Equal(0, result.ObtainedMarks);
    }

    [Fact]
    public async Task StartAttempt_ComputesDeadlineFromDuration_WhenNoScheduledEnd()
    {
        var (db, conn) = CreateSqliteDb();
        await using var _ = conn;
        await using var __ = db;

        var seed = await SeedScenarioAsync(db, durationMinutes: 45, endsAtUtc: null);
        var service = new AttemptService(db);

        var attempt = await service.StartAttemptAsync(seed.Exam.Id, seed.Student1.Id);

        Assert.NotNull(attempt.DeadlineUtc);
        var expected = attempt.StartedAtUtc.AddMinutes(45);
        Assert.True(Math.Abs((attempt.DeadlineUtc.Value - expected).TotalSeconds) < 1);
    }

    [Fact]
    public async Task GetAttemptAndGetActiveAttemptByExam_DoNotExtendDeadline_OnRefreshOrReconnect()
    {
        var (db, conn) = CreateSqliteDb();
        await using var _ = conn;
        await using var __ = db;

        var seed = await SeedScenarioAsync(db, durationMinutes: 30);
        var service = new AttemptService(db);

        var started = await service.StartAttemptAsync(seed.Exam.Id, seed.Student1.Id);
        await Task.Delay(50);

        var refreshedByExam = await service.GetActiveAttemptByExamAsync(seed.Exam.Id, seed.Student1.Id);
        var refreshedById = await service.GetAttemptAsync(started.Id, seed.Student1.Id);

        Assert.Equal(started.StartedAtUtc, refreshedByExam.StartedAtUtc);
        Assert.Equal(started.DeadlineUtc, refreshedByExam.DeadlineUtc);
        Assert.Equal(started.StartedAtUtc, refreshedById.StartedAtUtc);
        Assert.Equal(started.DeadlineUtc, refreshedById.DeadlineUtc);
    }

    [Fact]
    public async Task ExpiredAttemptFinalizerService_AutoFinalizesOverdueAttempt_WithoutStudentAction()
    {
        var (db, conn) = CreateSqliteDb();
        await using var _ = conn;
        await using var __ = db;

        var seed = await SeedScenarioAsync(db, durationMinutes: 10);
        var attemptService = new AttemptService(db);
        var attempt = await attemptService.StartAttemptAsync(seed.Exam.Id, seed.Student1.Id);

        await attemptService.SaveAnswerAsync(attempt.Id, new SaveAnswerRequestDto
        {
            QuestionId = seed.Q1.Id,
            SelectedOption = McqOption.B
        }, seed.Student1.Id);

        var row = await db.ExamAttempts.FirstAsync(a => a.Id == attempt.Id);
        row.DeadlineUtc = DateTime.UtcNow.AddSeconds(-5);
        await db.SaveChangesAsync();

        var services = new ServiceCollection();
        services.AddDbContext<AppDbContext>(options => options.UseSqlite(conn));
        services.AddScoped<IAttemptService, AttemptService>();
        await using var provider = services.BuildServiceProvider();

        var worker = new ExpiredAttemptFinalizerService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<ExpiredAttemptFinalizerService>.Instance);

        var finalizedCount = await worker.RunSweepOnceAsync();
        Assert.Equal(1, finalizedCount);

        // Second sweep is idempotent and does not re-score or create duplicates
        var secondSweep = await worker.RunSweepOnceAsync();
        Assert.Equal(0, secondSweep);

        await db.Entry(row).ReloadAsync();
        Assert.Equal(AttemptStatus.AutoSubmitted, row.Status);
        Assert.Equal(5, row.ObtainedMarks);
        Assert.True(row.IsPassed);
        Assert.Single(await db.ExamAttempts.ToListAsync());
    }

    [Fact]
    public async Task FinalizeExpiredAttemptsAsync_AutoFinalizesAttempt_WhenExaminationEndsAtUtcPassed()
    {
        var (db, conn) = CreateSqliteDb();
        await using var _ = conn;
        await using var __ = db;

        var seed = await SeedScenarioAsync(db, durationMinutes: null, endsAtUtc: DateTime.UtcNow.AddMinutes(30));
        var service = new AttemptService(db);

        var attempt = await service.StartAttemptAsync(seed.Exam.Id, seed.Student1.Id);

        // Simulate scheduled exam end time passing
        seed.Exam.EndsAtUtc = DateTime.UtcNow.AddSeconds(-5);
        var row = await db.ExamAttempts.FirstAsync(a => a.Id == attempt.Id);
        row.DeadlineUtc = DateTime.UtcNow.AddMinutes(10);
        await db.SaveChangesAsync();

        var count = await service.FinalizeExpiredAttemptsAsync();
        Assert.Equal(1, count);

        var result = await service.GetAttemptResultAsync(attempt.Id, seed.Student1.Id);
        Assert.Equal(AttemptStatus.AutoSubmitted, result.Status);
    }

    private sealed record SeedData(
        User Examiner1,
        User Examiner2,
        User Admin,
        User Student1,
        User Student2,
        Examination Exam,
        Question Q1,
        Question Q2);
}
