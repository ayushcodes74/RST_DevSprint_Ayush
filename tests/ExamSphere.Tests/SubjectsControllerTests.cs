using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs.Auth;
using ExamSphere.Api.DTOs.Subjects;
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

public class SubjectsControllerTests : IDisposable
{
    private const string TestJwtKey = "IntegrationTestSigningKey_AtLeast32Chars!";
    private const string DemoPassword = "SubjectPassword@123";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly SqliteConnection _connection;
    private readonly WebApplicationFactory<Program> _factory;
    private Guid _examinerId;

    public SubjectsControllerTests()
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

        SeedUsers();
    }

    private void SeedUsers()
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

        var admin = CreateUser("Admin User", "admin@subjects.test", UserRole.Admin);
        var examiner = CreateUser("Examiner User", "examiner@subjects.test", UserRole.Examiner);
        var student = CreateUser("Student User", "student@subjects.test", UserRole.Student);

        db.Users.AddRange(admin, examiner, student);
        db.SaveChanges();
        _examinerId = examiner.Id;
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
    public async Task SubjectsEndpoints_RejectAnonymousAndStudentMutations()
    {
        var anonClient = _factory.CreateClient();
        using var studentClient = await CreateAuthenticatedClientAsync("student@subjects.test");
        using var examinerClient = await CreateAuthenticatedClientAsync("examiner@subjects.test");

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonClient.GetAsync("/api/subjects")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonClient.PostAsJsonAsync("/api/subjects", new
        {
            name = "Physics",
            code = "PHY101"
        })).StatusCode);

        var createResp = await examinerClient.PostAsJsonAsync("/api/subjects", new
        {
            name = "Physics",
            code = "PHY101",
            description = "Mechanics"
        });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var created = await createResp.Content.ReadFromJsonAsync<SubjectResponseDto>(JsonOptions);

        // Students can read subjects but cannot create, update, or delete
        Assert.Equal(HttpStatusCode.OK, (await studentClient.GetAsync("/api/subjects")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await studentClient.PostAsJsonAsync("/api/subjects", new
        {
            name = "Chemistry",
            code = "CHM101"
        })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await studentClient.PutAsJsonAsync($"/api/subjects/{created!.Id}", new
        {
            name = "Physics II",
            code = "PHY102"
        })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await studentClient.DeleteAsync($"/api/subjects/{created.Id}")).StatusCode);
    }

    [Fact]
    public async Task Examiner_CanCreateListUpdateAndDeleteUnusedSubject()
    {
        using var examinerClient = await CreateAuthenticatedClientAsync("examiner@subjects.test");

        var createResp = await examinerClient.PostAsJsonAsync("/api/subjects", new
        {
            name = "Algorithms",
            code = " cs201 ",
            description = "Data structures and algorithms"
        });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var created = await createResp.Content.ReadFromJsonAsync<SubjectResponseDto>(JsonOptions);
        Assert.NotNull(created);
        Assert.Equal("CS201", created!.Code);

        var list = await examinerClient.GetFromJsonAsync<List<SubjectResponseDto>>("/api/subjects", JsonOptions);
        Assert.Contains(list!, s => s.Id == created.Id && s.Name == "Algorithms");

        var updateResp = await examinerClient.PutAsJsonAsync($"/api/subjects/{created.Id}", new
        {
            name = "Advanced Algorithms",
            code = "cs301",
            description = "Graph and DP algorithms"
        });
        Assert.Equal(HttpStatusCode.OK, updateResp.StatusCode);
        var updated = await updateResp.Content.ReadFromJsonAsync<SubjectResponseDto>(JsonOptions);
        Assert.Equal("Advanced Algorithms", updated!.Name);
        Assert.Equal("CS301", updated.Code);

        var deleteResp = await examinerClient.DeleteAsync($"/api/subjects/{created.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResp.StatusCode);

        var afterDelete = await examinerClient.GetAsync($"/api/subjects/{created.Id}");
        Assert.Equal(HttpStatusCode.NotFound, afterDelete.StatusCode);
    }

    [Fact]
    public async Task Subjects_RejectInvalidInputAndDuplicateCodes()
    {
        using var adminClient = await CreateAuthenticatedClientAsync("admin@subjects.test");

        var invalidResp = await adminClient.PostAsJsonAsync("/api/subjects", new
        {
            name = "",
            code = ""
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalidResp.StatusCode);

        var first = await adminClient.PostAsJsonAsync("/api/subjects", new
        {
            name = "Databases",
            code = "DB101"
        });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var firstDto = await first.Content.ReadFromJsonAsync<SubjectResponseDto>(JsonOptions);

        var second = await adminClient.PostAsJsonAsync("/api/subjects", new
        {
            name = "Operating Systems",
            code = "OS101"
        });
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        var secondDto = await second.Content.ReadFromJsonAsync<SubjectResponseDto>(JsonOptions);

        // Duplicate code on create
        var dupCreate = await adminClient.PostAsJsonAsync("/api/subjects", new
        {
            name = "Databases Copy",
            code = "db101"
        });
        Assert.Equal(HttpStatusCode.Conflict, dupCreate.StatusCode);

        // Duplicate code on update
        var dupUpdate = await adminClient.PutAsJsonAsync($"/api/subjects/{secondDto!.Id}", new
        {
            name = "Operating Systems",
            code = firstDto!.Code
        });
        Assert.Equal(HttpStatusCode.Conflict, dupUpdate.StatusCode);
    }

    [Fact]
    public async Task DeleteSubject_ReturnsConflict_WhenReferencedByQuestionOrExamination()
    {
        using var examinerClient = await CreateAuthenticatedClientAsync("examiner@subjects.test");

        var subjectWithQuestionResp = await examinerClient.PostAsJsonAsync("/api/subjects", new
        {
            name = "Networks",
            code = "NET101"
        });
        subjectWithQuestionResp.EnsureSuccessStatusCode();
        var subjectWithQuestion = await subjectWithQuestionResp.Content.ReadFromJsonAsync<SubjectResponseDto>(JsonOptions);

        var subjectWithExamResp = await examinerClient.PostAsJsonAsync("/api/subjects", new
        {
            name = "Security",
            code = "SEC101"
        });
        subjectWithExamResp.EnsureSuccessStatusCode();
        var subjectWithExam = await subjectWithExamResp.Content.ReadFromJsonAsync<SubjectResponseDto>(JsonOptions);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Questions.Add(new Question
            {
                SubjectId = subjectWithQuestion!.Id,
                Prompt = "What does TCP stand for?",
                OptionA = "Transmission Control Protocol",
                OptionB = "Transport Control Layer",
                OptionC = "Total Control Protocol",
                OptionD = "Transfer Control Protocol",
                CorrectOption = McqOption.A,
                Marks = 5,
                Difficulty = DifficultyLevel.Easy,
                CreatedByUserId = _examinerId
            });

            db.Examinations.Add(new Examination
            {
                Title = "Security Midterm",
                SubjectId = subjectWithExam!.Id,
                CreatedByUserId = _examinerId,
                TotalMarks = 10,
                PassingMarks = 5,
                IsPublished = false
            });

            await db.SaveChangesAsync();
        }

        var deleteQuestionSubject = await examinerClient.DeleteAsync($"/api/subjects/{subjectWithQuestion!.Id}");
        Assert.Equal(HttpStatusCode.Conflict, deleteQuestionSubject.StatusCode);

        var deleteExamSubject = await examinerClient.DeleteAsync($"/api/subjects/{subjectWithExam!.Id}");
        Assert.Equal(HttpStatusCode.Conflict, deleteExamSubject.StatusCode);

        // Verify both subjects still exist
        Assert.Equal(HttpStatusCode.OK, (await examinerClient.GetAsync($"/api/subjects/{subjectWithQuestion.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await examinerClient.GetAsync($"/api/subjects/{subjectWithExam.Id}")).StatusCode);
    }

    public void Dispose()
    {
        _factory.Dispose();
        _connection.Dispose();
    }
}
