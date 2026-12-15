using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs.Monitoring;
using ExamSphere.Api.Exceptions;
using ExamSphere.Api.Models;
using ExamSphere.Api.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Tests;

public class MonitoringServiceTests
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

    private static async Task<SeedData> SeedActiveAttemptAsync(AppDbContext db)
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
            FullName = "Admin",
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

        var subject = new Subject { Name = "Operating Systems", Code = "OS101" };
        var q1 = new Question
        {
            Subject = subject,
            Prompt = "What is a process?",
            OptionA = "Program in execution",
            OptionB = "Compiler",
            OptionC = "Linker",
            OptionD = "Editor",
            CorrectOption = McqOption.A,
            Marks = 5,
            Difficulty = DifficultyLevel.Easy,
            CreatedByUser = examiner1
        };

        var exam = new Examination
        {
            Title = "OS Midterm",
            Subject = subject,
            CreatedByUser = examiner1,
            DurationMinutes = 30,
            TotalMarks = 5,
            PassingMarks = 3,
            IsPublished = true
        };
        exam.ExamQuestions.Add(new ExamQuestion { Question = q1, QuestionOrder = 1 });
        exam.ExamAssignments.Add(new ExamAssignment { Student = student1, Status = AssignmentStatus.Assigned });

        db.Users.AddRange(examiner1, examiner2, admin, student1, student2);
        db.Subjects.Add(subject);
        db.Questions.Add(q1);
        db.Examinations.Add(exam);
        await db.SaveChangesAsync();

        var attemptService = new AttemptService(db);
        var attempt = await attemptService.StartAttemptAsync(exam.Id, student1.Id);

        return new SeedData(examiner1, examiner2, admin, student1, student2, exam, attempt.Id);
    }

    [Theory]
    [InlineData(ActivityEventType.TabHidden)]
    [InlineData(ActivityEventType.WindowBlur)]
    [InlineData(ActivityEventType.FullscreenExit)]
    [InlineData(ActivityEventType.CopyAttempt)]
    [InlineData(ActivityEventType.PasteAttempt)]
    [InlineData(ActivityEventType.ContextMenu)]
    public async Task LogEventAsync_PersistsAllSupportedEventTypes_WithServerUtcAndOwnership(ActivityEventType eventType)
    {
        var (db, conn) = CreateSqliteDb();
        await using var _ = conn;
        await using var __ = db;

        var seed = await SeedActiveAttemptAsync(db);
        var service = new MonitoringService(db);

        var logged = await service.LogEventAsync(seed.AttemptId, new LogActivityEventRequestDto
        {
            EventType = eventType,
            Details = "unit-test"
        }, seed.Student1.Id);

        Assert.NotNull(logged.Id);
        Assert.False(logged.Suppressed);
        Assert.Equal(eventType, logged.EventType);

        var saved = await db.ExamActivityLogs.FirstAsync(l => l.Id == logged.Id);
        Assert.Equal(seed.Exam.Id, saved.ExaminationId);
        Assert.Equal(seed.Student1.Id, saved.StudentId);
        Assert.Equal(seed.AttemptId, saved.ExamAttemptId);
    }

    [Fact]
    public async Task LogEventAsync_ThrowsForbidden_WhenAttemptBelongsToAnotherStudent()
    {
        var (db, conn) = CreateSqliteDb();
        await using var _ = conn;
        await using var __ = db;

        var seed = await SeedActiveAttemptAsync(db);
        var service = new MonitoringService(db);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.LogEventAsync(seed.AttemptId, new LogActivityEventRequestDto
            {
                EventType = ActivityEventType.TabHidden
            }, seed.Student2.Id));
    }

    [Fact]
    public async Task LogEventAsync_RejectsSubmittedOrExpiredAttempts()
    {
        var (db, conn) = CreateSqliteDb();
        await using var _ = conn;
        await using var __ = db;

        var seed = await SeedActiveAttemptAsync(db);
        var attemptService = new AttemptService(db);
        var monitoringService = new MonitoringService(db);

        await attemptService.SubmitAttemptAsync(seed.AttemptId, seed.Student1.Id);

        await Assert.ThrowsAsync<BadRequestException>(() =>
            monitoringService.LogEventAsync(seed.AttemptId, new LogActivityEventRequestDto
            {
                EventType = ActivityEventType.WindowBlur
            }, seed.Student1.Id));
    }

    [Fact]
    public async Task LogEventAsync_SuppressesDuplicateWithinCooldown_AndEnforcesSummaryAccess()
    {
        var (db, conn) = CreateSqliteDb();
        await using var _ = conn;
        await using var __ = db;

        var seed = await SeedActiveAttemptAsync(db);
        var service = new MonitoringService(db);

        var first = await service.LogEventAsync(seed.AttemptId, new LogActivityEventRequestDto
        {
            EventType = ActivityEventType.CopyAttempt
        }, seed.Student1.Id);
        var duplicate = await service.LogEventAsync(seed.AttemptId, new LogActivityEventRequestDto
        {
            EventType = ActivityEventType.CopyAttempt
        }, seed.Student1.Id);

        Assert.False(first.Suppressed);
        Assert.True(duplicate.Suppressed);
        Assert.Null(duplicate.Id);
        Assert.Single(await db.ExamActivityLogs.ToListAsync());

        // Examiner2 cannot view logs or summary for Examiner1's exam
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.GetExaminationActivityLogsAsync(seed.Exam.Id, seed.Examiner2.Id, UserRole.Examiner));

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.GetExaminationActivitySummaryAsync(seed.Exam.Id, seed.Examiner2.Id, UserRole.Examiner));

        // Examiner1 and Admin can view logs and summary
        var logs = await service.GetExaminationActivityLogsAsync(seed.Exam.Id, seed.Examiner1.Id, UserRole.Examiner);
        var summary = await service.GetExaminationActivitySummaryAsync(seed.Exam.Id, seed.Admin.Id, UserRole.Admin);

        Assert.Single(logs);
        Assert.Equal(1, summary.TotalEvents);
        Assert.Single(summary.Students);
        Assert.Equal(1, summary.Students[0].EventCounts[ActivityEventType.CopyAttempt]);
    }

    [Fact]
    public async Task LogEventAsync_ThrowsNotFound_WhenAttemptDoesNotExist()
    {
        var (db, conn) = CreateSqliteDb();
        await using var _ = conn;
        await using var __ = db;

        var seed = await SeedActiveAttemptAsync(db);
        var service = new MonitoringService(db);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.LogEventAsync(Guid.NewGuid(), new LogActivityEventRequestDto
            {
                EventType = ActivityEventType.TabHidden
            }, seed.Student1.Id));
    }

    [Fact]
    public async Task LogEventAsync_ThrowsBadRequest_WhenDeadlinePassed()
    {
        var (db, conn) = CreateSqliteDb();
        await using var _ = conn;
        await using var __ = db;

        var seed = await SeedActiveAttemptAsync(db);
        var attempt = await db.ExamAttempts.FirstAsync(a => a.Id == seed.AttemptId);
        attempt.DeadlineUtc = DateTime.UtcNow.AddSeconds(-5);
        await db.SaveChangesAsync();

        var service = new MonitoringService(db);

        await Assert.ThrowsAsync<BadRequestException>(() =>
            service.LogEventAsync(seed.AttemptId, new LogActivityEventRequestDto
            {
                EventType = ActivityEventType.TabHidden
            }, seed.Student1.Id));
    }

    [Fact]
    public async Task LogEventAsync_ThrowsBadRequest_WhenEventTypeIsUndefined()
    {
        var (db, conn) = CreateSqliteDb();
        await using var _ = conn;
        await using var __ = db;

        var seed = await SeedActiveAttemptAsync(db);
        var service = new MonitoringService(db);

        await Assert.ThrowsAsync<BadRequestException>(() =>
            service.LogEventAsync(seed.AttemptId, new LogActivityEventRequestDto
            {
                EventType = (ActivityEventType)999
            }, seed.Student1.Id));
    }

    [Fact]
    public async Task LogEventAsync_SanitizesControlCharactersInDetails()
    {
        var (db, conn) = CreateSqliteDb();
        await using var _ = conn;
        await using var __ = db;

        var seed = await SeedActiveAttemptAsync(db);
        var service = new MonitoringService(db);

        var logged = await service.LogEventAsync(seed.AttemptId, new LogActivityEventRequestDto
        {
            EventType = ActivityEventType.PasteAttempt,
            Details = "line1\r\nline2\t\0end"
        }, seed.Student1.Id);

        Assert.Equal("line1line2end", logged.Details);
    }

    [Fact]
    public async Task LogEventAsync_ThrowsTooManyRequests_WhenPerAttemptLimitExceeded()
    {
        var (db, conn) = CreateSqliteDb();
        await using var _ = conn;
        await using var __ = db;

        var seed = await SeedActiveAttemptAsync(db);

        var oldTimestamp = DateTime.UtcNow.AddMinutes(-10);
        for (var i = 0; i < 200; i++)
        {
            db.ExamActivityLogs.Add(new ExamActivityLog
            {
                ExamAttemptId = seed.AttemptId,
                ExaminationId = seed.Exam.Id,
                StudentId = seed.Student1.Id,
                EventType = ActivityEventType.WindowBlur,
                OccurredAtUtc = oldTimestamp
            });
        }
        await db.SaveChangesAsync();

        var service = new MonitoringService(db);

        await Assert.ThrowsAsync<TooManyRequestsException>(() =>
            service.LogEventAsync(seed.AttemptId, new LogActivityEventRequestDto
            {
                EventType = ActivityEventType.TabHidden
            }, seed.Student1.Id));
    }

    private sealed record SeedData(
        User Examiner1,
        User Examiner2,
        User Admin,
        User Student1,
        User Student2,
        Examination Exam,
        Guid AttemptId);
}
