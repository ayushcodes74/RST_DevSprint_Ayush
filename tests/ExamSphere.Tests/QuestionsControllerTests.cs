using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs.Auth;
using ExamSphere.Api.DTOs.Questions;
using ExamSphere.Api.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ExamSphere.Tests;

public class QuestionsControllerTests : IDisposable
{
    private const string TestJwtKey = "IntegrationTestSigningKey_AtLeast32Chars!";
    private const string DemoPassword = "QuestionPassword@123";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly SqliteConnection _connection;
    private readonly WebApplicationFactory<Program> _factory;
    private Guid _examinerAId;
    private Guid _subject1Id;
    private Guid _subject2Id;

    public QuestionsControllerTests()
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

        SeedData();
    }

    private void SeedData()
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

        var admin = CreateUser("Admin User", "admin@questions.test", UserRole.Admin);
        var examinerA = CreateUser("Examiner A", "examiner.a@questions.test", UserRole.Examiner);
        var examinerB = CreateUser("Examiner B", "examiner.b@questions.test", UserRole.Examiner);
        var student = CreateUser("Student User", "student@questions.test", UserRole.Student);

        var subject1 = new Subject { Name = "Software Engineering", Code = "SE101" };
        var subject2 = new Subject { Name = "Cloud Computing", Code = "CC201" };

        db.Users.AddRange(admin, examinerA, examinerB, student);
        db.Subjects.AddRange(subject1, subject2);
        db.SaveChanges();

        _examinerAId = examinerA.Id;
        _subject1Id = subject1.Id;
        _subject2Id = subject2.Id;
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
    public async Task QuestionsEndpoints_RejectAnonymousAndStudentUsers()
    {
        var anonClient = _factory.CreateClient();
        using var studentClient = await CreateAuthenticatedClientAsync("student@questions.test");

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonClient.GetAsync("/api/questions")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await studentClient.GetAsync("/api/questions")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await studentClient.PostAsJsonAsync("/api/questions", new
        {
            subjectId = _subject1Id,
            prompt = "Test?",
            optionA = "1",
            optionB = "2",
            optionC = "3",
            optionD = "4",
            correctOption = "A",
            marks = 5,
            difficulty = "Easy"
        })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await studentClient.PutAsJsonAsync($"/api/questions/{Guid.NewGuid()}", new
        {
            subjectId = _subject1Id,
            prompt = "Test?",
            optionA = "1",
            optionB = "2",
            optionC = "3",
            optionD = "4",
            correctOption = "A",
            marks = 5,
            difficulty = "Easy"
        })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await studentClient.DeleteAsync($"/api/questions/{Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task Examiner_CanCreateAndUpdateQuestion_AndValidationRejectsInvalidInput()
    {
        using var examinerClient = await CreateAuthenticatedClientAsync("examiner.a@questions.test");

        // Invalid whitespace option -> 400
        var invalidCreate = await examinerClient.PostAsJsonAsync("/api/questions", new
        {
            subjectId = _subject1Id,
            prompt = "What is CI/CD?",
            optionA = "Continuous Integration",
            optionB = "   ",
            optionC = "Code Inspection",
            optionD = "None",
            correctOption = "A",
            marks = 5,
            difficulty = "Medium"
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalidCreate.StatusCode);

        // Out-of-range marks -> 400
        var invalidMarks = await examinerClient.PostAsJsonAsync("/api/questions", new
        {
            subjectId = _subject1Id,
            prompt = "What is CI/CD?",
            optionA = "A",
            optionB = "B",
            optionC = "C",
            optionD = "D",
            correctOption = "A",
            marks = 0,
            difficulty = "Medium"
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalidMarks.StatusCode);

        // Valid create -> 201
        var createResp = await examinerClient.PostAsJsonAsync("/api/questions", new
        {
            subjectId = _subject1Id,
            prompt = "Which HTTP method is idempotent?",
            optionA = "POST",
            optionB = "PUT",
            optionC = "CONNECT",
            optionD = "None",
            correctOption = "B",
            marks = 5,
            difficulty = "Medium"
        });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var created = await createResp.Content.ReadFromJsonAsync<QuestionResponseDto>(JsonOptions);
        Assert.NotNull(created);
        Assert.Equal(McqOption.B, created!.CorrectOption);

        // Update with nonexistent subject -> 404
        var missingSubjectUpdate = await examinerClient.PutAsJsonAsync($"/api/questions/{created.Id}", new
        {
            subjectId = Guid.NewGuid(),
            prompt = "Updated prompt",
            optionA = "A",
            optionB = "B",
            optionC = "C",
            optionD = "D",
            correctOption = "A",
            marks = 10,
            difficulty = "Hard"
        });
        Assert.Equal(HttpStatusCode.NotFound, missingSubjectUpdate.StatusCode);

        // Valid update -> 200
        var updateResp = await examinerClient.PutAsJsonAsync($"/api/questions/{created.Id}", new
        {
            subjectId = _subject2Id,
            prompt = "Which HTTP status code indicates Created?",
            optionA = "200",
            optionB = "201",
            optionC = "204",
            optionD = "400",
            correctOption = "B",
            marks = 10,
            difficulty = "Hard"
        });
        Assert.Equal(HttpStatusCode.OK, updateResp.StatusCode);
        var updated = await updateResp.Content.ReadFromJsonAsync<QuestionResponseDto>(JsonOptions);
        Assert.Equal(_subject2Id, updated!.SubjectId);
        Assert.Equal("Cloud Computing", updated.SubjectName);
        Assert.Equal("Which HTTP status code indicates Created?", updated.Prompt);
        Assert.Equal(10, updated.Marks);
        Assert.Equal(DifficultyLevel.Hard, updated.Difficulty);
    }

    [Fact]
    public async Task CrossExaminerAccessIsForbidden_WhileAdminCanManageAnyQuestion()
    {
        using var examinerAClient = await CreateAuthenticatedClientAsync("examiner.a@questions.test");
        using var examinerBClient = await CreateAuthenticatedClientAsync("examiner.b@questions.test");
        using var adminClient = await CreateAuthenticatedClientAsync("admin@questions.test");

        var createResp = await examinerAClient.PostAsJsonAsync("/api/questions", new
        {
            subjectId = _subject1Id,
            prompt = "Examiner A private question",
            optionA = "Opt 1",
            optionB = "Opt 2",
            optionC = "Opt 3",
            optionD = "Opt 4",
            correctOption = "C",
            marks = 4,
            difficulty = "Easy"
        });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var created = await createResp.Content.ReadFromJsonAsync<QuestionResponseDto>(JsonOptions);

        // Examiner B cannot list, get, update, or delete Examiner A's question
        var examinerBList = await examinerBClient.GetFromJsonAsync<List<QuestionResponseDto>>("/api/questions", JsonOptions);
        Assert.DoesNotContain(examinerBList!, q => q.Id == created!.Id);

        Assert.Equal(HttpStatusCode.Forbidden, (await examinerBClient.GetAsync($"/api/questions/{created!.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await examinerBClient.PutAsJsonAsync($"/api/questions/{created.Id}", new
        {
            subjectId = _subject1Id,
            prompt = "Tampered",
            optionA = "1",
            optionB = "2",
            optionC = "3",
            optionD = "4",
            correctOption = "A",
            marks = 1,
            difficulty = "Easy"
        })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await examinerBClient.DeleteAsync($"/api/questions/{created.Id}")).StatusCode);

        // Admin can update and delete Examiner A's question
        var adminUpdate = await adminClient.PutAsJsonAsync($"/api/questions/{created.Id}", new
        {
            subjectId = _subject1Id,
            prompt = "Admin reviewed question",
            optionA = "Opt 1",
            optionB = "Opt 2",
            optionC = "Opt 3",
            optionD = "Opt 4",
            correctOption = "D",
            marks = 8,
            difficulty = "Medium"
        });
        Assert.Equal(HttpStatusCode.OK, adminUpdate.StatusCode);

        var adminDelete = await adminClient.DeleteAsync($"/api/questions/{created.Id}");
        Assert.Equal(HttpStatusCode.NoContent, adminDelete.StatusCode);
    }

    [Fact]
    public async Task DeleteQuestion_ReturnsConflict_WhenUsedInExamination()
    {
        using var examinerAClient = await CreateAuthenticatedClientAsync("examiner.a@questions.test");

        var createResp = await examinerAClient.PostAsJsonAsync("/api/questions", new
        {
            subjectId = _subject1Id,
            prompt = "Locked exam question",
            optionA = "A",
            optionB = "B",
            optionC = "C",
            optionD = "D",
            correctOption = "A",
            marks = 5,
            difficulty = "Easy"
        });
        createResp.EnsureSuccessStatusCode();
        var created = await createResp.Content.ReadFromJsonAsync<QuestionResponseDto>(JsonOptions);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var exam = new Examination
            {
                Title = "SE Exam",
                SubjectId = _subject1Id,
                CreatedByUserId = _examinerAId,
                TotalMarks = 5,
                PassingMarks = 3,
                IsPublished = false
            };
            exam.ExamQuestions.Add(new ExamQuestion
            {
                QuestionId = created!.Id,
                QuestionOrder = 1
            });
            db.Examinations.Add(exam);
            await db.SaveChangesAsync();
        }

        var deleteResp = await examinerAClient.DeleteAsync($"/api/questions/{created!.Id}");
        Assert.Equal(HttpStatusCode.Conflict, deleteResp.StatusCode);
    }

    public void Dispose()
    {
        _factory.Dispose();
        _connection.Dispose();
    }
}
