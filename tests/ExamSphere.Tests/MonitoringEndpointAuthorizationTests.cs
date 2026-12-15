using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs.Auth;
using ExamSphere.Api.Models;
using ExamSphere.Api.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ExamSphere.Tests;

public class MonitoringEndpointAuthorizationTests : IDisposable
{
    private const string TestJwtKey = "IntegrationTestSigningKey_AtLeast32Chars!";
    private const string DemoPassword = "TestPassword@123";

    private readonly SqliteConnection _connection;
    private readonly WebApplicationFactory<Program> _factory;

    private Guid _examId;
    private Guid _attemptId;
    private Guid _questionId;

    public MonitoringEndpointAuthorizationTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("Jwt:Key", TestJwtKey);
            builder.UseSetting("Jwt:Issuer", "ExamSphere.Api");
            builder.UseSetting("Jwt:Audience", "ExamSphere.Client");
            builder.UseSetting("Jwt:ExpiryMinutes", "60");
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Host=localhost;Database=unused");

            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
                services.RemoveAll<DbContextOptions<AppDbContext>>();
                services.RemoveAll<AppDbContext>();
                services.AddDbContext<AppDbContext>(options => options.UseSqlite(_connection));
            });
        });

        SeedDatabase();
    }

    private void SeedDatabase()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();

        db.Database.EnsureCreated();

        User CreateUser(string name, string email, UserRole role)
        {
            var u = new User { FullName = name, Email = email, Role = role, IsActive = true };
            u.PasswordHash = hasher.HashPassword(u, DemoPassword);
            return u;
        }

        var admin = CreateUser("Admin", "admin@test.local", UserRole.Admin);
        var ownerExaminer = CreateUser("Owner Examiner", "owner@test.local", UserRole.Examiner);
        var otherExaminer = CreateUser("Other Examiner", "other@test.local", UserRole.Examiner);
        var student1 = CreateUser("Student One", "student1@test.local", UserRole.Student);
        var student2 = CreateUser("Student Two", "student2@test.local", UserRole.Student);

        var subject = new Subject { Name = "Security", Code = "SEC101" };
        var question = new Question
        {
            Subject = subject,
            Prompt = "What does 403 mean?",
            OptionA = "Unauthorized",
            OptionB = "Forbidden",
            OptionC = "Not Found",
            OptionD = "OK",
            CorrectOption = McqOption.B,
            Marks = 10,
            Difficulty = DifficultyLevel.Easy,
            CreatedByUser = ownerExaminer
        };

        var exam = new Examination
        {
            Title = "Security Exam",
            Subject = subject,
            CreatedByUser = ownerExaminer,
            DurationMinutes = 30,
            TotalMarks = 10,
            PassingMarks = 5,
            IsPublished = true
        };
        exam.ExamQuestions.Add(new ExamQuestion { Question = question, QuestionOrder = 1 });
        exam.ExamAssignments.Add(new ExamAssignment { Student = student1, Status = AssignmentStatus.Assigned });

        db.Users.AddRange(admin, ownerExaminer, otherExaminer, student1, student2);
        db.Subjects.Add(subject);
        db.Questions.Add(question);
        db.Examinations.Add(exam);
        db.SaveChanges();

        var attemptService = scope.ServiceProvider.GetRequiredService<IAttemptService>();
        var attempt = attemptService.StartAttemptAsync(exam.Id, student1.Id).GetAwaiter().GetResult();

        var monitoringService = scope.ServiceProvider.GetRequiredService<IMonitoringService>();
        monitoringService.LogEventAsync(attempt.Id, new ExamSphere.Api.DTOs.Monitoring.LogActivityEventRequestDto
        {
            EventType = ActivityEventType.TabHidden,
            Details = "seeded-event"
        }, student1.Id).GetAwaiter().GetResult();

        _examId = exam.Id;
        _attemptId = attempt.Id;
        _questionId = question.Id;
    }

    private async Task<HttpClient> CreateAuthenticatedClientAsync(string email)
    {
        var client = _factory.CreateClient();
        var loginResp = await client.PostAsJsonAsync("/api/auth/login", new LoginRequestDto
        {
            Email = email,
            Password = DemoPassword
        });
        loginResp.EnsureSuccessStatusCode();

        var payload = await loginResp.Content.ReadFromJsonAsync<LoginResponseDto>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", payload!.Token);
        return client;
    }

    [Fact]
    public async Task AnonymousRequests_AreRejectedWith401()
    {
        var client = _factory.CreateClient();

        var postActivity = await client.PostAsJsonAsync($"/api/attempts/{_attemptId}/activity", new
        {
            eventType = "TabHidden"
        });
        var getLogs = await client.GetAsync($"/api/examinations/{_examId}/activity");
        var getSummary = await client.GetAsync($"/api/examinations/{_examId}/activity/summary");

        Assert.Equal(HttpStatusCode.Unauthorized, postActivity.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, getLogs.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, getSummary.StatusCode);
    }

    [Fact]
    public async Task Student_CannotAccessExaminerOrAdminMonitoringGetEndpoints()
    {
        using var studentClient = await CreateAuthenticatedClientAsync("student1@test.local");

        var getLogs = await studentClient.GetAsync($"/api/examinations/{_examId}/activity");
        var getSummary = await studentClient.GetAsync($"/api/examinations/{_examId}/activity/summary");

        Assert.Equal(HttpStatusCode.Forbidden, getLogs.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, getSummary.StatusCode);
    }

    [Fact]
    public async Task Examiner_CannotPostToStudentActivityEndpoint()
    {
        using var examinerClient = await CreateAuthenticatedClientAsync("owner@test.local");

        var resp = await examinerClient.PostAsJsonAsync($"/api/attempts/{_attemptId}/activity", new
        {
            eventType = "TabHidden"
        });

        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
    }

    [Fact]
    public async Task AdminAndOwningExaminer_CanViewActivity_WhileNonOwningExaminerIsForbidden()
    {
        using var adminClient = await CreateAuthenticatedClientAsync("admin@test.local");
        using var ownerClient = await CreateAuthenticatedClientAsync("owner@test.local");
        using var otherClient = await CreateAuthenticatedClientAsync("other@test.local");

        Assert.Equal(HttpStatusCode.OK, (await adminClient.GetAsync($"/api/examinations/{_examId}/activity")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await adminClient.GetAsync($"/api/examinations/{_examId}/activity/summary")).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await ownerClient.GetAsync($"/api/examinations/{_examId}/activity")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ownerClient.GetAsync($"/api/examinations/{_examId}/activity/summary")).StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, (await otherClient.GetAsync($"/api/examinations/{_examId}/activity")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await otherClient.GetAsync($"/api/examinations/{_examId}/activity/summary")).StatusCode);
    }

    [Fact]
    public async Task MissingExamination_Returns404NotFound()
    {
        using var adminClient = await CreateAuthenticatedClientAsync("admin@test.local");
        var missingId = Guid.NewGuid();

        Assert.Equal(HttpStatusCode.NotFound, (await adminClient.GetAsync($"/api/examinations/{missingId}/activity")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await adminClient.GetAsync($"/api/examinations/{missingId}/activity/summary")).StatusCode);
    }

    [Fact]
    public async Task CrossStudent_CannotAccessModifySubmitOrLogActivityOnAnotherStudentsAttempt()
    {
        using var student2Client = await CreateAuthenticatedClientAsync("student2@test.local");

        var getAttempt = await student2Client.GetAsync($"/api/attempts/{_attemptId}");
        var getAnswers = await student2Client.GetAsync($"/api/attempts/{_attemptId}/answers");
        var saveAnswer = await student2Client.PutAsJsonAsync($"/api/attempts/{_attemptId}/answers", new
        {
            questionId = _questionId,
            selectedOption = "B"
        });
        var submitAttempt = await student2Client.PostAsync($"/api/attempts/{_attemptId}/submit", null);
        var getResult = await student2Client.GetAsync($"/api/attempts/{_attemptId}/result");
        var postActivity = await student2Client.PostAsJsonAsync($"/api/attempts/{_attemptId}/activity", new
        {
            eventType = "CopyAttempt"
        });

        Assert.Equal(HttpStatusCode.Forbidden, getAttempt.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, getAnswers.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, saveAnswer.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, submitAttempt.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, getResult.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, postActivity.StatusCode);
    }

    [Fact]
    public async Task InvalidEnumEventType_Returns400BadRequest()
    {
        using var student1Client = await CreateAuthenticatedClientAsync("student1@test.local");

        var resp = await student1Client.PostAsJsonAsync($"/api/attempts/{_attemptId}/activity", new
        {
            eventType = 999
        });

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }

    [Fact]
    public async Task CreateExaminationAndListStudents_RequireExaminerOrAdminRole()
    {
        var anonClient = _factory.CreateClient();
        using var studentClient = await CreateAuthenticatedClientAsync("student1@test.local");
        using var examinerClient = await CreateAuthenticatedClientAsync("owner@test.local");

        var anonCreate = await anonClient.PostAsJsonAsync("/api/examinations", new { title = "X" });
        var studentCreate = await studentClient.PostAsJsonAsync("/api/examinations", new { title = "X" });
        var studentListStudents = await studentClient.GetAsync("/api/examinations/students");
        var examinerListStudents = await examinerClient.GetAsync("/api/examinations/students");

        Assert.Equal(HttpStatusCode.Unauthorized, anonCreate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, studentCreate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, studentListStudents.StatusCode);
        Assert.Equal(HttpStatusCode.OK, examinerListStudents.StatusCode);
    }

    [Fact]
    public async Task ExportAndReviewEndpoints_EnforceRoleAndOwnership()
    {
        using var studentClient = await CreateAuthenticatedClientAsync("student1@test.local");
        using var ownerClient = await CreateAuthenticatedClientAsync("owner@test.local");
        using var otherClient = await CreateAuthenticatedClientAsync("other@test.local");
        using var adminClient = await CreateAuthenticatedClientAsync("admin@test.local");

        Assert.Equal(HttpStatusCode.Forbidden, (await studentClient.GetAsync($"/api/examinations/{_examId}/activity/export")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await otherClient.GetAsync($"/api/examinations/{_examId}/activity/export")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ownerClient.GetAsync($"/api/examinations/{_examId}/activity/export")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await adminClient.GetAsync($"/api/examinations/{_examId}/activity/export")).StatusCode);
    }

    public void Dispose()
    {
        _factory.Dispose();
        _connection.Dispose();
    }
}
