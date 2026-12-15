using ExamSphere.Api.DTOs;
using ExamSphere.Api.DTOs.Attempts;
using ExamSphere.Api.Extensions;
using ExamSphere.Api.Models;
using ExamSphere.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExamSphere.Api.Controllers;

[ApiController]
[Authorize]
public class ResultsController : ControllerBase
{
    private readonly IAttemptService _attemptService;

    public ResultsController(IAttemptService attemptService)
    {
        _attemptService = attemptService;
    }

    /// <summary>
    /// Student-facing endpoint: returns all finalized results for the logged-in student.
    /// </summary>
    [HttpGet("api/results/my")]
    [Authorize(Roles = nameof(UserRole.Student))]
    [ProducesResponseType(typeof(IReadOnlyList<AttemptResultDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AttemptResultDto>>> GetMyResults()
    {
        var results = await _attemptService.GetMyResultsAsync(User.GetUserId());
        return Ok(results);
    }

    /// <summary>
    /// Examiner/Admin endpoint: returns finalized student results for an examination.
    /// Examiners can view results only for examinations they created.
    /// </summary>
    [HttpGet("api/examinations/{examinationId:guid}/results")]
    [Authorize(Roles = $"{nameof(UserRole.Admin)},{nameof(UserRole.Examiner)}")]
    [ProducesResponseType(typeof(IReadOnlyList<ExamResultSummaryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<ExamResultSummaryDto>>> GetExaminationResults(Guid examinationId)
    {
        var results = await _attemptService.GetExaminationResultsAsync(
            examinationId,
            User.GetUserId(),
            User.GetUserRole());

        return Ok(results);
    }
}
