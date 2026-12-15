using ExamSphere.Api.Data;
using ExamSphere.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Controllers;

public class ResetDemoAttemptRequestDto
{
    public Guid? ExaminationId { get; set; }
    public string? StudentEmail { get; set; }
}

[ApiController]
[Route("api/[controller]")]
public class DevController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IPasswordHasher<User> _passwordHasher;
    private readonly IConfiguration _configuration;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<DevController> _logger;

    public DevController(
        AppDbContext db,
        IPasswordHasher<User> passwordHasher,
        IConfiguration configuration,
        IHostEnvironment environment,
        ILogger<DevController> logger)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _configuration = configuration;
        _environment = environment;
        _logger = logger;
    }

    /// <summary>
    /// Development-only endpoint to create demo Admin, Examiner, and Student accounts
    /// using passwords configured in user-secrets or environment variables.
    /// Existing accounts are never overwritten.
    /// </summary>
    [HttpPost("seed-users")]
    public async Task<IActionResult> SeedDemoUsers()
    {
        if (!_environment.IsDevelopment())
        {
            return NotFound();
        }

        var result = await DbSeeder.SeedDemoUsersAsync(_db, _passwordHasher, _configuration, _logger);
        return Ok(result);
    }

    /// <summary>
    /// Development-only endpoint to reset a demo student's attempt(s) so a fresh attempt
    /// can be started through the UI without altering production single-attempt rules.
    /// </summary>
    [HttpPost("reset-student-attempt")]
    public async Task<IActionResult> ResetStudentAttempt([FromBody] ResetDemoAttemptRequestDto? request)
    {
        if (!_environment.IsDevelopment())
        {
            return NotFound();
        }

        var email = (request?.StudentEmail
            ?? _configuration["DemoUsers:StudentEmail"]
            ?? "student@examsphere.local")
            .Trim()
            .ToLowerInvariant();

        var student = await _db.Users
            .FirstOrDefaultAsync(u => u.Email == email && u.Role == UserRole.Student);

        if (student is null)
        {
            return NotFound(new { message = $"Student '{email}' was not found." });
        }

        var attemptsQuery = _db.ExamAttempts.Where(a => a.StudentId == student.Id);
        var assignmentsQuery = _db.ExamAssignments.Where(ea => ea.StudentId == student.Id);

        if (request?.ExaminationId is Guid examId)
        {
            attemptsQuery = attemptsQuery.Where(a => a.ExaminationId == examId);
            assignmentsQuery = assignmentsQuery.Where(ea => ea.ExaminationId == examId);
        }

        var attempts = await attemptsQuery.ToListAsync();
        var assignments = await assignmentsQuery.ToListAsync();

        _db.ExamAttempts.RemoveRange(attempts);

        foreach (var assignment in assignments)
        {
            assignment.Status = AssignmentStatus.Assigned;
            assignment.StartedAtUtc = null;
            assignment.SubmittedAtUtc = null;
            assignment.Score = null;
        }

        await _db.SaveChangesAsync();

        _logger.LogInformation(
            "Dev reset cleared {AttemptCount} attempt(s) and reset {AssignmentCount} assignment(s) for {Email}.",
            attempts.Count, assignments.Count, email);

        return Ok(new
        {
            studentEmail = email,
            attemptsRemoved = attempts.Count,
            assignmentsReset = assignments.Count
        });
    }
}
