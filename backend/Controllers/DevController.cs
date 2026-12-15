using ExamSphere.Api.Data;
using ExamSphere.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace ExamSphere.Api.Controllers;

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
}
