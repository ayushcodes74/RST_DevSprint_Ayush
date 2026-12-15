using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs.Auth;
using ExamSphere.Api.DTOs.Users;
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

public class UsersControllerTests : IDisposable
{
    private const string TestJwtKey = "IntegrationTestSigningKey_AtLeast32Chars!";
    private const string DemoPassword = "AdminPassword@123";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly SqliteConnection _connection;
    private readonly WebApplicationFactory<Program> _factory;
    private Guid _adminId;

    public UsersControllerTests()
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

        var admin = CreateUser("Main Admin", "admin@users.test", UserRole.Admin);
        var examiner = CreateUser("Test Examiner", "examiner@users.test", UserRole.Examiner);
        var student = CreateUser("Test Student", "student@users.test", UserRole.Student);

        db.Users.AddRange(admin, examiner, student);
        db.SaveChanges();
        _adminId = admin.Id;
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
    public async Task UsersEndpoints_RejectAnonymousAndNonAdminUsers()
    {
        var anonClient = _factory.CreateClient();
        using var studentClient = await CreateAuthenticatedClientAsync("student@users.test");
        using var examinerClient = await CreateAuthenticatedClientAsync("examiner@users.test");

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonClient.GetAsync("/api/users")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await studentClient.GetAsync("/api/users")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await examinerClient.GetAsync("/api/users")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await examinerClient.PostAsJsonAsync("/api/users", new
        {
            fullName = "X",
            email = "x@users.test",
            password = "Password123",
            role = "Student"
        })).StatusCode);
    }

    [Fact]
    public async Task Admin_CanCreateListUpdateAndDeactivateReactivateUsers_WithoutExposingSecrets()
    {
        using var adminClient = await CreateAuthenticatedClientAsync("admin@users.test");

        // 1. Create
        var createResp = await adminClient.PostAsJsonAsync("/api/users", new
        {
            fullName = "New Examiner",
            email = "new.examiner@users.test",
            password = "NewPassword@123",
            role = "Examiner",
            isActive = true
        });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);

        var rawCreateJson = await createResp.Content.ReadAsStringAsync();
        Assert.DoesNotContain("passwordHash", rawCreateJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("NewPassword@123", rawCreateJson, StringComparison.Ordinal);

        var created = await createResp.Content.ReadFromJsonAsync<AdminUserDto>(JsonOptions);
        Assert.NotNull(created);
        Assert.Equal(UserRole.Examiner, created!.Role);
        Assert.True(created.IsActive);

        // 2. List
        var list = await adminClient.GetFromJsonAsync<List<AdminUserDto>>("/api/users", JsonOptions);
        Assert.NotNull(list);
        Assert.Contains(list!, u => u.Id == created.Id);

        // 3. Update
        var updateResp = await adminClient.PutAsJsonAsync($"/api/users/{created.Id}", new
        {
            fullName = "Updated Examiner",
            email = "updated.examiner@users.test",
            role = "Examiner",
            password = "UpdatedPassword@123"
        });
        Assert.Equal(HttpStatusCode.OK, updateResp.StatusCode);

        // 4. Deactivate -> login fails with 401
        var deactivateResp = await adminClient.PatchAsJsonAsync($"/api/users/{created.Id}/status", new
        {
            isActive = false
        });
        Assert.Equal(HttpStatusCode.OK, deactivateResp.StatusCode);

        var anonClient = _factory.CreateClient();
        var deactivatedLogin = await anonClient.PostAsJsonAsync("/api/auth/login", new LoginRequestDto
        {
            Email = "updated.examiner@users.test",
            Password = "UpdatedPassword@123"
        });
        Assert.Equal(HttpStatusCode.Unauthorized, deactivatedLogin.StatusCode);

        // 5. Reactivate -> login succeeds with 200
        var reactivateResp = await adminClient.PatchAsJsonAsync($"/api/users/{created.Id}/status", new
        {
            isActive = true
        });
        Assert.Equal(HttpStatusCode.OK, reactivateResp.StatusCode);

        var reactivatedLogin = await anonClient.PostAsJsonAsync("/api/auth/login", new LoginRequestDto
        {
            Email = "updated.examiner@users.test",
            Password = "UpdatedPassword@123"
        });
        Assert.Equal(HttpStatusCode.OK, reactivatedLogin.StatusCode);
    }

    [Fact]
    public async Task CreateAndStatus_RejectDuplicateEmailInvalidInputAndSelfDeactivation()
    {
        using var adminClient = await CreateAuthenticatedClientAsync("admin@users.test");

        var duplicateResp = await adminClient.PostAsJsonAsync("/api/users", new
        {
            fullName = "Duplicate",
            email = "student@users.test",
            password = "Password@123",
            role = "Student"
        });
        Assert.Equal(HttpStatusCode.Conflict, duplicateResp.StatusCode);

        var invalidRoleResp = await adminClient.PostAsJsonAsync("/api/users", new
        {
            fullName = "Bad Role",
            email = "badrole@users.test",
            password = "Password@123",
            role = 999
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalidRoleResp.StatusCode);

        var selfDeactivateResp = await adminClient.PatchAsJsonAsync($"/api/users/{_adminId}/status", new
        {
            isActive = false
        });
        Assert.Equal(HttpStatusCode.BadRequest, selfDeactivateResp.StatusCode);
    }

    public void Dispose()
    {
        _factory.Dispose();
        _connection.Dispose();
    }
}
