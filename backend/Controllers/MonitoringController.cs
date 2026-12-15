using ExamSphere.Api.DTOs;
using ExamSphere.Api.DTOs.Monitoring;
using ExamSphere.Api.Extensions;
using ExamSphere.Api.Models;
using ExamSphere.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExamSphere.Api.Controllers;

[ApiController]
[Authorize]
public class MonitoringController : ControllerBase
{
    private readonly IMonitoringService _monitoringService;

    public MonitoringController(IMonitoringService monitoringService)
    {
        _monitoringService = monitoringService;
    }

    /// <summary>
    /// Student-facing endpoint: records a browser activity event for an active InProgress attempt.
    /// </summary>
    [HttpPost("api/attempts/{attemptId:guid}/activity")]
    [Authorize(Roles = nameof(UserRole.Student))]
    [RequestSizeLimit(4096)]
    [ProducesResponseType(typeof(ActivityLogResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<ActivityLogResponseDto>> LogActivity(
        Guid attemptId,
        [FromBody] LogActivityEventRequestDto request)
    {
        var result = await _monitoringService.LogEventAsync(attemptId, request, User.GetUserId());
        return Ok(result);
    }

    /// <summary>
    /// Examiner/Admin endpoint: retrieves detailed browser activity logs for an examination.
    /// Examiners can view logs only for examinations they created.
    /// </summary>
    [HttpGet("api/examinations/{examinationId:guid}/activity")]
    [Authorize(Roles = $"{nameof(UserRole.Admin)},{nameof(UserRole.Examiner)}")]
    [ProducesResponseType(typeof(IReadOnlyList<ExamActivityLogItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<ExamActivityLogItemDto>>> GetExaminationActivityLogs(Guid examinationId)
    {
        var logs = await _monitoringService.GetExaminationActivityLogsAsync(
            examinationId,
            User.GetUserId(),
            User.GetUserRole());

        return Ok(logs);
    }

    /// <summary>
    /// Examiner/Admin endpoint: retrieves per-student activity event counts for an examination.
    /// </summary>
    [HttpGet("api/examinations/{examinationId:guid}/activity/summary")]
    [Authorize(Roles = $"{nameof(UserRole.Admin)},{nameof(UserRole.Examiner)}")]
    [ProducesResponseType(typeof(ExamActivitySummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ExamActivitySummaryDto>> GetExaminationActivitySummary(Guid examinationId)
    {
        var summary = await _monitoringService.GetExaminationActivitySummaryAsync(
            examinationId,
            User.GetUserId(),
            User.GetUserRole());

        return Ok(summary);
    }
}
