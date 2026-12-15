using ExamSphere.Api.Controllers;
using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs.Attempts;
using ExamSphere.Api.Models;
using ExamSphere.Api.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;

namespace ExamSphere.Tests;

public class DevControllerTests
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

    private sealed class FakeHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "ExamSphere.Api";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    [Fact]
    public async Task ResetStudentAttempt_ReturnsNotFound_InProduction()
    {
        var (db, conn) = CreateSqliteDb();
        await using var _ = conn;
        await using var __ = db;

        var controller = new DevController(
            db,
            new PasswordHasher<User>(),
            new ConfigurationBuilder().Build(),
            new FakeHostEnvironment(Environments.Production),
            NullLogger<DevController>.Instance);

        var result = await controller.ResetStudentAttempt(null);
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task ResetStudentAttempt_ClearsAttemptAndResetsAssignment_InDevelopment()
    {
        var (db, conn) = CreateSqliteDb();
        await using var _ = conn;
        await using var __ = db;

        var examiner = new User
        {
            FullName = "Examiner",
            Email = "examiner@examsphere.local",
            PasswordHash = "hash",
            Role = UserRole.Examiner
        };
        var student = new User
        {
            FullName = "Demo Student",
            Email = "student@examsphere.local",
            PasswordHash = "hash",
            Role = UserRole.Student
        };
        var subject = new Subject { Name = "CS", Code = "CS101" };
        var q1 = new Question
        {
            Subject = subject,
            Prompt = "Q1",
            OptionA = "A",
            OptionB = "B",
            OptionC = "C",
            OptionD = "D",
            CorrectOption = McqOption.A,
            Marks = 10,
            Difficulty = DifficultyLevel.Easy,
            CreatedByUser = examiner
        };
        var exam = new Examination
        {
            Title = "Computer Science - MCQ Test 1",
            Subject = subject,
            CreatedByUser = examiner,
            DurationMinutes = 10,
            TotalMarks = 10,
            PassingMarks = 5,
            IsPublished = true
        };
        exam.ExamQuestions.Add(new ExamQuestion { Question = q1, QuestionOrder = 1 });
        exam.ExamAssignments.Add(new ExamAssignment { Student = student, Status = AssignmentStatus.Assigned });

        db.Users.AddRange(examiner, student);
        db.Subjects.Add(subject);
        db.Questions.Add(q1);
        db.Examinations.Add(exam);
        await db.SaveChangesAsync();

        var attemptService = new AttemptService(db);
        var started = await attemptService.StartAttemptAsync(exam.Id, student.Id);
        await attemptService.SaveAnswerAsync(started.Id, new SaveAnswerRequestDto
        {
            QuestionId = q1.Id,
            SelectedOption = McqOption.A
        }, student.Id);
        await attemptService.SubmitAttemptAsync(started.Id, student.Id);

        var controller = new DevController(
            db,
            new PasswordHasher<User>(),
            new ConfigurationBuilder().Build(),
            new FakeHostEnvironment(Environments.Development),
            NullLogger<DevController>.Instance);

        var resetResponse = await controller.ResetStudentAttempt(new ResetDemoAttemptRequestDto
        {
            ExaminationId = exam.Id,
            StudentEmail = student.Email
        });

        Assert.IsType<OkObjectResult>(resetResponse);
        Assert.Empty(await db.ExamAttempts.ToListAsync());
        Assert.Empty(await db.StudentAnswers.ToListAsync());

        var assignment = await db.ExamAssignments.FirstAsync(a => a.ExaminationId == exam.Id && a.StudentId == student.Id);
        Assert.Equal(AssignmentStatus.Assigned, assignment.Status);
        Assert.Null(assignment.Score);

        // Student can now start a fresh attempt cleanly
        var freshAttempt = await attemptService.StartAttemptAsync(exam.Id, student.Id);
        Assert.Equal(AttemptStatus.InProgress, freshAttempt.Status);
        Assert.Empty(freshAttempt.SavedAnswers);
    }
}
