using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs.Examinations;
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
}
