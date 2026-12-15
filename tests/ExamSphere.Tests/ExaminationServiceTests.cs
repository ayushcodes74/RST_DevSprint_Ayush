using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs.Examinations;
using ExamSphere.Api.Exceptions;
using ExamSphere.Api.Models;
using ExamSphere.Api.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Tests;

public class ExaminationServiceTests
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

    [Fact]
    public async Task UpdateAsync_PreservesQuestionsOrderAndAssignments_WhenUpdatingStartTimeWithSameQuestions()
    {
        var (db, conn) = CreateSqliteDb();
        await using var _ = conn;
        await using var __ = db;

        var examiner = new User
        {
            FullName = "Examiner One",
            Email = "examiner@examsphere.local",
            PasswordHash = "hash",
            Role = UserRole.Examiner
        };
        var student = new User
        {
            FullName = "Student One",
            Email = "student@examsphere.local",
            PasswordHash = "hash",
            Role = UserRole.Student
        };
        var subject = new Subject { Name = "Math", Code = "MATH101" };

        var q1 = new Question
        {
            Subject = subject,
            Prompt = "Q1",
            OptionA = "A",
            OptionB = "B",
            OptionC = "C",
            OptionD = "D",
            CorrectOption = McqOption.A,
            Marks = 5,
            Difficulty = DifficultyLevel.Easy,
            CreatedByUser = examiner
        };
        var q2 = new Question
        {
            Subject = subject,
            Prompt = "Q2",
            OptionA = "A",
            OptionB = "B",
            OptionC = "C",
            OptionD = "D",
            CorrectOption = McqOption.B,
            Marks = 5,
            Difficulty = DifficultyLevel.Medium,
            CreatedByUser = examiner
        };

        db.Users.AddRange(examiner, student);
        db.Subjects.Add(subject);
        db.Questions.AddRange(q1, q2);
        await db.SaveChangesAsync();

        var service = new ExaminationService(db);

        var initialStart = new DateTime(2026, 12, 15, 10, 0, 0, DateTimeKind.Utc);
        var created = await service.CreateAsync(new CreateExaminationRequestDto
        {
            Title = "Quiz 1",
            SubjectId = subject.Id,
            QuestionIds = new List<Guid> { q1.Id, q2.Id },
            TotalMarks = 10,
            PassingMarks = 5,
            DurationMinutes = 10,
            StartsAtUtc = initialStart,
            IsPublished = true,
            AssignedStudentIds = new List<Guid> { student.Id }
        }, examiner.Id, UserRole.Examiner);

        var updatedStart = initialStart.AddHours(1);
        var updated = await service.UpdateAsync(created.Id, new UpdateExaminationRequestDto
        {
            Title = "Quiz 1",
            SubjectId = subject.Id,
            QuestionIds = new List<Guid> { q1.Id, q2.Id },
            TotalMarks = 10,
            PassingMarks = 5,
            DurationMinutes = 10,
            StartsAtUtc = updatedStart,
            IsPublished = true
        }, examiner.Id, UserRole.Examiner);

        Assert.Equal(updatedStart, updated.StartsAtUtc);
        Assert.Equal(10, updated.TotalMarks);
        Assert.Equal(5, updated.PassingMarks);
        Assert.Equal(10, updated.DurationMinutes);
        Assert.True(updated.IsPublished);

        Assert.Equal(2, updated.Questions.Count);
        Assert.Equal(q1.Id, updated.Questions[0].Question.Id);
        Assert.Equal(1, updated.Questions[0].QuestionOrder);
        Assert.Equal(q2.Id, updated.Questions[1].Question.Id);
        Assert.Equal(2, updated.Questions[1].QuestionOrder);

        // Existing student assignment must be preserved
        Assert.Single(updated.AssignedStudents);
        Assert.Equal(student.Id, updated.AssignedStudents[0].StudentId);
    }

    [Fact]
    public async Task CreateAsync_PersistsExamAndAppearsInExaminersList()
    {
        var (db, conn) = CreateSqliteDb();
        await using var _ = conn;
        await using var __ = db;

        var examiner = new User { FullName = "Examiner", Email = "ex@test.local", PasswordHash = "h", Role = UserRole.Examiner };
        var student = new User { FullName = "Student", Email = "st@test.local", PasswordHash = "h", Role = UserRole.Student };
        var subject = new Subject { Name = "Physics", Code = "PHY101" };
        var q1 = new Question
        {
            Subject = subject,
            Prompt = "Unit of force?",
            OptionA = "Newton",
            OptionB = "Joule",
            OptionC = "Watt",
            OptionD = "Pascal",
            CorrectOption = McqOption.A,
            Marks = 4,
            Difficulty = DifficultyLevel.Easy,
            CreatedByUser = examiner
        };

        db.Users.AddRange(examiner, student);
        db.Subjects.Add(subject);
        db.Questions.Add(q1);
        await db.SaveChangesAsync();

        var service = new ExaminationService(db);
        var created = await service.CreateAsync(new CreateExaminationRequestDto
        {
            Title = "Physics Quiz",
            SubjectId = subject.Id,
            QuestionIds = new List<Guid> { q1.Id },
            PassingMarks = 2,
            DurationMinutes = 20,
            IsPublished = true,
            AssignedStudentIds = new List<Guid> { student.Id }
        }, examiner.Id, UserRole.Examiner);

        Assert.Equal(4, created.TotalMarks);
        Assert.Single(created.Questions);
        Assert.Single(created.AssignedStudents);

        var list = await service.GetAllAsync(examiner.Id, UserRole.Examiner);
        Assert.Single(list);
        Assert.Equal(created.Id, list[0].Id);
        Assert.Equal("Physics Quiz", list[0].Title);
    }

    [Fact]
    public async Task CreateAsync_RejectsInvalidDatesPassingMarksSubjectAndCrossSubjectQuestion()
    {
        var (db, conn) = CreateSqliteDb();
        await using var _ = conn;
        await using var __ = db;

        var examiner = new User { FullName = "Examiner", Email = "ex@test.local", PasswordHash = "h", Role = UserRole.Examiner };
        var s1 = new Subject { Name = "Math", Code = "M1" };
        var s2 = new Subject { Name = "History", Code = "H1" };
        var qHistory = new Question
        {
            Subject = s2,
            Prompt = "Q",
            OptionA = "A",
            OptionB = "B",
            OptionC = "C",
            OptionD = "D",
            CorrectOption = McqOption.A,
            Marks = 5,
            Difficulty = DifficultyLevel.Easy,
            CreatedByUser = examiner
        };
        var qMath = new Question
        {
            Subject = s1,
            Prompt = "Q2",
            OptionA = "A",
            OptionB = "B",
            OptionC = "C",
            OptionD = "D",
            CorrectOption = McqOption.A,
            Marks = 5,
            Difficulty = DifficultyLevel.Easy,
            CreatedByUser = examiner
        };

        db.Users.Add(examiner);
        db.Subjects.AddRange(s1, s2);
        db.Questions.AddRange(qHistory, qMath);
        await db.SaveChangesAsync();

        var service = new ExaminationService(db);
        var now = DateTime.UtcNow;

        // Invalid date range (end <= start)
        await Assert.ThrowsAsync<BadRequestException>(() => service.CreateAsync(new CreateExaminationRequestDto
        {
            Title = "Bad Dates",
            SubjectId = s1.Id,
            QuestionIds = new List<Guid> { qMath.Id },
            PassingMarks = 2,
            StartsAtUtc = now.AddHours(2),
            EndsAtUtc = now.AddHours(1)
        }, examiner.Id, UserRole.Examiner));

        // Passing marks > total marks
        await Assert.ThrowsAsync<BadRequestException>(() => service.CreateAsync(new CreateExaminationRequestDto
        {
            Title = "Bad Marks",
            SubjectId = s1.Id,
            QuestionIds = new List<Guid> { qMath.Id },
            PassingMarks = 10
        }, examiner.Id, UserRole.Examiner));

        // Missing subject
        await Assert.ThrowsAsync<NotFoundException>(() => service.CreateAsync(new CreateExaminationRequestDto
        {
            Title = "Missing Subject",
            SubjectId = Guid.NewGuid(),
            QuestionIds = new List<Guid> { qMath.Id },
            PassingMarks = 2
        }, examiner.Id, UserRole.Examiner));

        // Question from another subject
        await Assert.ThrowsAsync<BadRequestException>(() => service.CreateAsync(new CreateExaminationRequestDto
        {
            Title = "Wrong Subject Question",
            SubjectId = s1.Id,
            QuestionIds = new List<Guid> { qHistory.Id },
            PassingMarks = 2
        }, examiner.Id, UserRole.Examiner));
    }

    [Fact]
    public async Task UpdateAsync_ThrowsForbidden_WhenExaminerDoesNotOwnExamination()
    {
        var (db, conn) = CreateSqliteDb();
        await using var _ = conn;
        await using var __ = db;

        var owner = new User { FullName = "Owner", Email = "owner@test.local", PasswordHash = "h", Role = UserRole.Examiner };
        var other = new User { FullName = "Other", Email = "other@test.local", PasswordHash = "h", Role = UserRole.Examiner };
        var subject = new Subject { Name = "Bio", Code = "BIO1" };
        var q = new Question
        {
            Subject = subject,
            Prompt = "Q",
            OptionA = "A",
            OptionB = "B",
            OptionC = "C",
            OptionD = "D",
            CorrectOption = McqOption.A,
            Marks = 5,
            Difficulty = DifficultyLevel.Easy,
            CreatedByUser = owner
        };

        db.Users.AddRange(owner, other);
        db.Subjects.Add(subject);
        db.Questions.Add(q);
        await db.SaveChangesAsync();

        var service = new ExaminationService(db);
        var created = await service.CreateAsync(new CreateExaminationRequestDto
        {
            Title = "Bio Quiz",
            SubjectId = subject.Id,
            QuestionIds = new List<Guid> { q.Id },
            PassingMarks = 2
        }, owner.Id, UserRole.Examiner);

        await Assert.ThrowsAsync<ForbiddenException>(() => service.UpdateAsync(created.Id, new UpdateExaminationRequestDto
        {
            Title = "Hijacked",
            SubjectId = subject.Id,
            QuestionIds = new List<Guid>(),
            PassingMarks = 0
        }, other.Id, UserRole.Examiner));
    }

    [Fact]
    public async Task GetActiveStudentsAsync_ReturnsOnlyActiveStudents()
    {
        var (db, conn) = CreateSqliteDb();
        await using var _ = conn;
        await using var __ = db;

        db.Users.AddRange(
            new User { FullName = "Admin", Email = "a@test.local", PasswordHash = "h", Role = UserRole.Admin, IsActive = true },
            new User { FullName = "Examiner", Email = "e@test.local", PasswordHash = "h", Role = UserRole.Examiner, IsActive = true },
            new User { FullName = "Active Student", Email = "s1@test.local", PasswordHash = "h", Role = UserRole.Student, IsActive = true },
            new User { FullName = "Inactive Student", Email = "s2@test.local", PasswordHash = "h", Role = UserRole.Student, IsActive = false }
        );
        await db.SaveChangesAsync();

        var service = new ExaminationService(db);
        var students = await service.GetActiveStudentsAsync();

        Assert.Single(students);
        Assert.Equal("s1@test.local", students[0].Email);
    }
}
