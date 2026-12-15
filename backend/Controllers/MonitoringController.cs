using System.Text;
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
    /// Student-facing endpoint: records a browser or camera activity signal for an active InProgress attempt.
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
    /// Student-facing endpoint: records a batch of queued activity events after temporary network loss.
    /// </summary>
    [HttpPost("api/attempts/{attemptId:guid}/activity/batch")]
    [Authorize(Roles = nameof(UserRole.Student))]
    [RequestSizeLimit(16384)]
    [ProducesResponseType(typeof(IReadOnlyList<ActivityLogResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<IReadOnlyList<ActivityLogResponseDto>>> LogActivityBatch(
        Guid attemptId,
        [FromBody] BatchLogActivityRequestDto request)
    {
        var result = await _monitoringService.LogBatchAsync(attemptId, request, User.GetUserId());
        return Ok(result);
    }

    /// <summary>
    /// Examiner/Admin endpoint: retrieves paginated and filtered browser activity logs for an examination.
    /// </summary>
    [HttpGet("api/examinations/{examinationId:guid}/activity")]
    [Authorize(Roles = $"{nameof(UserRole.Admin)},{nameof(UserRole.Examiner)}")]
    [ProducesResponseType(typeof(PagedActivityLogsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PagedActivityLogsDto>> GetExaminationActivityLogs(
        Guid examinationId,
        [FromQuery] ActivityLogFilterDto filter)
    {
        var logs = await _monitoringService.GetExaminationActivityLogsAsync(
            examinationId,
            filter,
            User.GetUserId(),
            User.GetUserRole());

        return Ok(logs);
    }

    /// <summary>
    /// Examiner/Admin endpoint: retrieves per-student activity counts and deterministic review-priority scores.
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

    /// <summary>
    /// Examiner/Admin endpoint: updates the review status of an activity log and records an audit trail entry.
    /// </summary>
    [HttpPatch("api/examinations/{examinationId:guid}/activity/{logId:guid}/review")]
    [Authorize(Roles = $"{nameof(UserRole.Admin)},{nameof(UserRole.Examiner)}")]
    [ProducesResponseType(typeof(ExamActivityLogItemDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ExamActivityLogItemDto>> ReviewActivityLog(
        Guid examinationId,
        Guid logId,
        [FromBody] ReviewActivityLogRequestDto request)
    {
        var updated = await _monitoringService.ReviewActivityLogAsync(
            examinationId,
            logId,
            request,
            User.GetUserId(),
            User.GetUserRole());

        return Ok(updated);
    }

    /// <summary>
    /// Examiner/Admin endpoint: exports an examination's monitoring report as CSV.
    /// </summary>
    [HttpGet("api/examinations/{examinationId:guid}/activity/export")]
    [Authorize(Roles = $"{nameof(UserRole.Admin)},{nameof(UserRole.Examiner)}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ExportExaminationActivityCsv(Guid examinationId)
    {
        var (fileName, csvContent) = await _monitoringService.ExportExaminationActivityCsvAsync(
            examinationId,
            User.GetUserId(),
            User.GetUserRole());

        return File(Encoding.UTF8.GetBytes(csvContent), "text/csv; charset=utf-8", fileName);
    }
}
