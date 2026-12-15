using ExamSphere.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Data;

public class DemoSeedResult
{
    public List<string> Created { get; } = new();
    public List<string> SkippedExisting { get; } = new();
    public List<string> SkippedMissingPassword { get; } = new();
}

/// <summary>
/// Safely seeds demo Admin, Examiner, and Student accounts in development
/// without overwriting existing users or resetting their passwords on restart.
/// </summary>
public static class DbSeeder
{
    public static async Task<DemoSeedResult> SeedDemoUsersAsync(
        AppDbContext db,
        IPasswordHasher<User> passwordHasher,
        IConfiguration configuration,
        ILogger logger)
    {
        var result = new DemoSeedResult();

        var demoSpecs = new[]
        {
            new
            {
                FullName = "ExamSphere Admin",
                Email = (configuration["DemoUsers:AdminEmail"] ?? "admin@examsphere.local").Trim().ToLowerInvariant(),
                Password = configuration["DemoUsers:AdminPassword"],
                Role = UserRole.Admin
            },
            new
            {
                FullName = "ExamSphere Examiner",
                Email = (configuration["DemoUsers:ExaminerEmail"] ?? "examiner@examsphere.local").Trim().ToLowerInvariant(),
                Password = configuration["DemoUsers:ExaminerPassword"],
                Role = UserRole.Examiner
            },
            new
            {
                FullName = "ExamSphere Student",
                Email = (configuration["DemoUsers:StudentEmail"] ?? "student@examsphere.local").Trim().ToLowerInvariant(),
                Password = configuration["DemoUsers:StudentPassword"],
                Role = UserRole.Student
            }
        };

        foreach (var spec in demoSpecs)
        {
            var exists = await db.Users.AnyAsync(u => u.Email == spec.Email);
            if (exists)
            {
                result.SkippedExisting.Add(spec.Email);
                continue;
            }

            if (string.IsNullOrWhiteSpace(spec.Password))
            {
                result.SkippedMissingPassword.Add($"{spec.Role} ({spec.Email})");
                logger.LogWarning(
                    "Demo {Role} account '{Email}' was not seeded because DemoUsers:{Role}Password is not configured.",
                    spec.Role, spec.Email, spec.Role);
                continue;
            }

            var user = new User
            {
                FullName = spec.FullName,
                Email = spec.Email,
                Role = spec.Role,
                IsActive = true
            };
            user.PasswordHash = passwordHasher.HashPassword(user, spec.Password);

            db.Users.Add(user);
            result.Created.Add(spec.Email);
        }

        if (result.Created.Count > 0)
        {
            await db.SaveChangesAsync();
            logger.LogInformation("Seeded demo accounts: {Emails}", string.Join(", ", result.Created));
        }

        return result;
    }
}
