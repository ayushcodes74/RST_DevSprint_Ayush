using ExamSphere.Api.DTOs;
using ExamSphere.Api.DTOs.Attempts;
using ExamSphere.Api.Extensions;
using ExamSphere.Api.Models;
using ExamSphere.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExamSphere.Api.Controllers;

[ApiController]
[Authorize(Roles = nameof(UserRole.Student))]
public class AttemptsController : ControllerBase
{
    private readonly IAttemptService _attemptService;

    public AttemptsController(IAttemptService attemptService)
    {
        _attemptService = attemptService;
    }

    /// <summary>
    /// Starts a new attempt for an assigned, published examination within its availability window.
    /// </summary>
    [HttpPost("api/examinations/{examinationId:guid}/attempts/start")]
    [ProducesResponseType(typeof(ExamAttemptDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ExamAttemptDto>> StartAttempt(Guid examinationId)
    {
        var attempt = await _attemptService.StartAttemptAsync(examinationId, User.GetUserId());
        return CreatedAtAction(nameof(GetAttempt), new { attemptId = attempt.Id }, attempt);
    }

    /// <summary>
    /// Retrieves the authenticated student's attempt for an examination (auto-finalizes if expired).
    /// </summary>
    [HttpGet("api/examinations/{examinationId:guid}/attempt")]
    [ProducesResponseType(typeof(ExamAttemptDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ExamAttemptDto>> GetAttemptByExamination(Guid examinationId)
    {
        var attempt = await _attemptService.GetActiveAttemptByExamAsync(examinationId, User.GetUserId());
        return Ok(attempt);
    }

    /// <summary>
    /// Retrieves an attempt owned by the authenticated student without exposing correct answers.
    /// </summary>
    [HttpGet("api/attempts/{attemptId:guid}")]
    [ProducesResponseType(typeof(ExamAttemptDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ExamAttemptDto>> GetAttempt(Guid attemptId)
    {
        var attempt = await _attemptService.GetAttemptAsync(attemptId, User.GetUserId());
        return Ok(attempt);
    }

    /// <summary>
    /// Saves or updates a student's selected MCQ option for an active attempt.
    /// </summary>
    [HttpPut("api/attempts/{attemptId:guid}/answers")]
    [ProducesResponseType(typeof(SavedAnswerDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SavedAnswerDto>> SaveAnswer(
        Guid attemptId,
        [FromBody] SaveAnswerRequestDto request)
    {
        var saved = await _attemptService.SaveAnswerAsync(attemptId, request, User.GetUserId());
        return Ok(saved);
    }

    /// <summary>
    /// Retrieves the student's saved answers for their own attempt without exposing correct answers.
    /// </summary>
    [HttpGet("api/attempts/{attemptId:guid}/answers")]
    [ProducesResponseType(typeof(IReadOnlyList<SavedAnswerDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<SavedAnswerDto>>> GetSavedAnswers(Guid attemptId)
    {
        var answers = await _attemptService.GetSavedAnswersAsync(attemptId, User.GetUserId());
        return Ok(answers);
    }

    /// <summary>
    /// Explicitly submits and evaluates the attempt. Safe to call repeatedly (idempotent).
    /// </summary>
    [HttpPost("api/attempts/{attemptId:guid}/submit")]
    [ProducesResponseType(typeof(AttemptResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AttemptResultDto>> SubmitAttempt(Guid attemptId)
    {
        var result = await _attemptService.SubmitAttemptAsync(attemptId, User.GetUserId());
        return Ok(result);
    }

    /// <summary>
    /// Retrieves the finalized result for a specific attempt owned by the student.
    /// </summary>
    [HttpGet("api/attempts/{attemptId:guid}/result")]
    [ProducesResponseType(typeof(AttemptResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AttemptResultDto>> GetAttemptResult(Guid attemptId)
    {
        var result = await _attemptService.GetAttemptResultAsync(attemptId, User.GetUserId());
        return Ok(result);
    }
}
