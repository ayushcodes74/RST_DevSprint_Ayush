using System.Text;
using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs.Monitoring;
using ExamSphere.Api.Exceptions;
using ExamSphere.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

public class MonitoringService : IMonitoringService
{
    private const int DuplicateCooldownSeconds = 3;
    private const int MaxEventsPerAttempt = 200;

    private readonly AppDbContext _db;

    public MonitoringService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<ActivityLogResponseDto> LogEventAsync(
        Guid attemptId,
        LogActivityEventRequestDto request,
        Guid studentId)
    {
        if (!Enum.IsDefined(request.EventType))
        {
            throw new BadRequestException("Invalid browser activity event type.");
        }

        await using var transaction = await _db.Database.BeginTransactionAsync();

        var attempt = await ValidateActiveAttemptAsync(attemptId, studentId);
        var now = DateTime.UtcNow;
        var sanitizedDetails = SanitizeText(request.Details, 250);

        var response = await IngestSingleEventAsync(attempt, request, sanitizedDetails, studentId, now);
        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        return response;
    }

    public async Task<IReadOnlyList<ActivityLogResponseDto>> LogBatchAsync(
        Guid attemptId,
        BatchLogActivityRequestDto request,
        Guid studentId)
    {
        foreach (var item in request.Events)
        {
            if (!Enum.IsDefined(item.EventType))
            {
                throw new BadRequestException("Invalid browser activity event type in batch.");
            }
        }

        await using var transaction = await _db.Database.BeginTransactionAsync();

        var attempt = await ValidateActiveAttemptAsync(attemptId, studentId);
        var now = DateTime.UtcNow;
        var responses = new List<ActivityLogResponseDto>(request.Events.Count);

        foreach (var item in request.Events)
        {
            var sanitizedDetails = SanitizeText(item.Details, 250);
            var res = await IngestSingleEventAsync(attempt, item, sanitizedDetails, studentId, now);
            responses.Add(res);
        }

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        return responses;
    }

    public async Task<PagedActivityLogsDto> GetExaminationActivityLogsAsync(
        Guid examinationId,
        ActivityLogFilterDto filter,
        Guid currentUserId,
        UserRole currentRole)
    {
        await EnsureCanReviewExaminationAsync(examinationId, currentUserId, currentRole);

        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize, 1, 100);

        var query = _db.ExamActivityLogs
            .AsNoTracking()
            .Where(al => al.ExaminationId == examinationId);

        if (filter.StudentId.HasValue)
        {
            query = query.Where(al => al.StudentId == filter.StudentId.Value);
        }

        if (filter.EventType.HasValue)
        {
            query = query.Where(al => al.EventType == filter.EventType.Value);
        }

        if (filter.ReviewStatus.HasValue)
        {
            query = query.Where(al => al.ReviewStatus == filter.ReviewStatus.Value);
        }

        if (filter.FromUtc.HasValue)
        {
            query = query.Where(al => al.OccurredAtUtc >= filter.FromUtc.Value);
        }

        if (filter.ToUtc.HasValue)
        {
            query = query.Where(al => al.OccurredAtUtc <= filter.ToUtc.Value);
        }

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderByDescending(al => al.OccurredAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(al => new ExamActivityLogItemDto
            {
                Id = al.Id,
                ExamAttemptId = al.ExamAttemptId,
                AttemptStatus = al.ExamAttempt.Status,
                StudentId = al.StudentId,
                StudentName = al.Student.FullName,
                StudentEmail = al.Student.Email,
                EventType = al.EventType,
                DurationSeconds = al.DurationSeconds,
                Details = al.Details,
                OccurredAtUtc = al.OccurredAtUtc,
                ReviewStatus = al.ReviewStatus,
                ReviewedAtUtc = al.ReviewedAtUtc,
                ReviewerNotes = al.ReviewerNotes,
                ReviewAudits = al.ReviewAudits
                    .OrderByDescending(ra => ra.ReviewedAtUtc)
                    .Select(ra => new ActivityReviewAuditDto
                    {
                        Id = ra.Id,
                        ReviewerUserId = ra.ReviewerUserId,
                        ReviewerName = ra.ReviewerUser.FullName,
                        PreviousStatus = ra.PreviousStatus,
                        NewStatus = ra.NewStatus,
                        Notes = ra.Notes,
                        ReviewedAtUtc = ra.ReviewedAtUtc
                    })
                    .ToList()
            })
            .ToListAsync();

        return new PagedActivityLogsDto
        {
            Items = items,
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<ExamActivitySummaryDto> GetExaminationActivitySummaryAsync(
        Guid examinationId,
        Guid currentUserId,
        UserRole currentRole)
    {
        await EnsureCanReviewExaminationAsync(examinationId, currentUserId, currentRole);

        var logs = await _db.ExamActivityLogs
            .AsNoTracking()
            .Include(al => al.Student)
            .Include(al => al.ExamAttempt)
            .Where(al => al.ExaminationId == examinationId)
            .ToListAsync();

        var studentSummaries = logs
            .GroupBy(l => new
            {
                l.StudentId,
                StudentName = l.Student.FullName,
                StudentEmail = l.Student.Email,
                l.ExamAttemptId,
                AttemptStatus = l.ExamAttempt.Status
            })
            .Select(g =>
            {
                var priority = ReviewPriorityCalculator.Calculate(g);
                return new StudentActivitySummaryDto
                {
                    StudentId = g.Key.StudentId,
                    StudentName = g.Key.StudentName,
                    StudentEmail = g.Key.StudentEmail,
                    ExamAttemptId = g.Key.ExamAttemptId,
                    AttemptStatus = g.Key.AttemptStatus,
                    TotalEvents = g.Count(),
                    EventCounts = g.GroupBy(x => x.EventType).ToDictionary(eg => eg.Key, eg => eg.Count()),
                    ReviewPriorityScore = priority.Score,
                    ReviewPriorityLabel = priority.Label,
                    ReviewPriorityReasons = priority.Reasons,
                    LastEventAtUtc = g.Max(x => x.OccurredAtUtc)
                };
            })
            .OrderByDescending(s => s.ReviewPriorityScore)
            .ThenByDescending(s => s.TotalEvents)
            .ToList();

        return new ExamActivitySummaryDto
        {
            ExaminationId = examinationId,
            TotalEvents = logs.Count,
            Students = studentSummaries
        };
    }

    public async Task<ExamActivityLogItemDto> ReviewActivityLogAsync(
        Guid examinationId,
        Guid logId,
        ReviewActivityLogRequestDto request,
        Guid currentUserId,
        UserRole currentRole)
    {
        if (!Enum.IsDefined(request.NewStatus))
        {
            throw new BadRequestException("Invalid review status.");
        }

        await EnsureCanReviewExaminationAsync(examinationId, currentUserId, currentRole);

        var log = await _db.ExamActivityLogs
            .Include(al => al.Student)
            .Include(al => al.ExamAttempt)
            .Include(al => al.ReviewAudits)
                .ThenInclude(ra => ra.ReviewerUser)
            .FirstOrDefaultAsync(al => al.Id == logId && al.ExaminationId == examinationId)
            ?? throw new NotFoundException($"Activity log '{logId}' was not found for examination '{examinationId}'.");

        var now = DateTime.UtcNow;
        var sanitizedNotes = SanitizeText(request.Notes, 500);
        var previousStatus = log.ReviewStatus;

        log.ReviewStatus = request.NewStatus;
        log.ReviewedByUserId = currentUserId;
        log.ReviewedAtUtc = now;
        log.ReviewerNotes = sanitizedNotes;

        var audit = new ExamActivityReviewAudit
        {
            ExamActivityLogId = log.Id,
            ReviewerUserId = currentUserId,
            PreviousStatus = previousStatus,
            NewStatus = request.NewStatus,
            Notes = sanitizedNotes,
            ReviewedAtUtc = now
        };

        _db.ExamActivityReviewAudits.Add(audit);
        await _db.SaveChangesAsync();

        var reviewerName = await _db.Users
            .AsNoTracking()
            .Where(u => u.Id == currentUserId)
            .Select(u => u.FullName)
            .FirstOrDefaultAsync() ?? "Reviewer";

        var audits = log.ReviewAudits
            .OrderByDescending(ra => ra.ReviewedAtUtc)
            .Select(ra => new ActivityReviewAuditDto
            {
                Id = ra.Id,
                ReviewerUserId = ra.ReviewerUserId,
                ReviewerName = ra.ReviewerUser?.FullName ?? reviewerName,
                PreviousStatus = ra.PreviousStatus,
                NewStatus = ra.NewStatus,
                Notes = ra.Notes,
                ReviewedAtUtc = ra.ReviewedAtUtc
            })
            .ToList();

        return new ExamActivityLogItemDto
        {
            Id = log.Id,
            ExamAttemptId = log.ExamAttemptId,
            AttemptStatus = log.ExamAttempt.Status,
            StudentId = log.StudentId,
            StudentName = log.Student.FullName,
            StudentEmail = log.Student.Email,
            EventType = log.EventType,
            DurationSeconds = log.DurationSeconds,
            Details = log.Details,
            OccurredAtUtc = log.OccurredAtUtc,
            ReviewStatus = log.ReviewStatus,
            ReviewedAtUtc = log.ReviewedAtUtc,
            ReviewerNotes = log.ReviewerNotes,
            ReviewAudits = audits
        };
    }

    public async Task<(string FileName, string CsvContent)> ExportExaminationActivityCsvAsync(
        Guid examinationId,
        Guid currentUserId,
        UserRole currentRole)
    {
        var exam = await EnsureCanReviewExaminationAsync(examinationId, currentUserId, currentRole);

        var logs = await _db.ExamActivityLogs
            .AsNoTracking()
            .Include(al => al.Student)
            .Include(al => al.ExamAttempt)
            .Where(al => al.ExaminationId == examinationId)
            .OrderBy(al => al.Student.FullName)
            .ThenBy(al => al.OccurredAtUtc)
            .ToListAsync();

        var priorityByAttempt = logs
            .GroupBy(l => l.ExamAttemptId)
            .ToDictionary(g => g.Key, g => ReviewPriorityCalculator.Calculate(g));

        var sb = new StringBuilder();
        sb.AppendLine(
            "ExaminationId,ExaminationTitle,ExamAttemptId,AttemptStatus,StudentName,StudentEmail,ReviewPriorityScore,ReviewPriorityLabel,ReviewPriorityReasons,LogId,EventType,OccurredAtUtc,DurationSeconds,Details,ReviewStatus,ReviewedAtUtc,ReviewerNotes");

        foreach (var log in logs)
        {
            var priority = priorityByAttempt[log.ExamAttemptId];
            var row = new[]
            {
                EscapeCsv(exam.Id.ToString()),
                EscapeCsv(exam.Title),
                EscapeCsv(log.ExamAttemptId.ToString()),
                EscapeCsv(log.ExamAttempt.Status.ToString()),
                EscapeCsv(log.Student.FullName),
                EscapeCsv(log.Student.Email),
                EscapeCsv(priority.Score.ToString()),
                EscapeCsv(priority.Label),
                EscapeCsv(string.Join("; ", priority.Reasons)),
                EscapeCsv(log.Id.ToString()),
                EscapeCsv(log.EventType.ToString()),
                EscapeCsv(log.OccurredAtUtc.ToString("O")),
                EscapeCsv(log.DurationSeconds?.ToString() ?? string.Empty),
                EscapeCsv(log.Details ?? string.Empty),
                EscapeCsv(log.ReviewStatus.ToString()),
                EscapeCsv(log.ReviewedAtUtc?.ToString("O") ?? string.Empty),
                EscapeCsv(log.ReviewerNotes ?? string.Empty)
            };
            sb.AppendLine(string.Join(",", row));
        }

        var safeFileName = $"examsphere-activity-{examinationId:N}.csv";
        return (safeFileName, sb.ToString());
    }

    private async Task<ExamAttempt> ValidateActiveAttemptAsync(Guid attemptId, Guid studentId)
    {
        var attempt = await _db.ExamAttempts
            .Include(a => a.Examination)
            .FirstOrDefaultAsync(a => a.Id == attemptId)
            ?? throw new NotFoundException($"Attempt '{attemptId}' was not found.");

        if (attempt.StudentId != studentId)
        {
            throw new ForbiddenException("You do not have permission to log activity for this attempt.");
        }

        if (attempt.Status != AttemptStatus.InProgress)
        {
            throw new BadRequestException("Browser activity can only be logged for an active InProgress attempt.");
        }

        if (!attempt.Examination.IsPublished)
        {
            throw new BadRequestException("This examination is not published.");
        }

        var now = DateTime.UtcNow;
        if ((attempt.DeadlineUtc.HasValue && now >= attempt.DeadlineUtc.Value) ||
            (attempt.Examination.EndsAtUtc.HasValue && now >= attempt.Examination.EndsAtUtc.Value))
        {
            throw new BadRequestException("The attempt deadline has passed.");
        }

        return attempt;
    }

    private async Task<ActivityLogResponseDto> IngestSingleEventAsync(
        ExamAttempt attempt,
        LogActivityEventRequestDto request,
        string? sanitizedDetails,
        Guid studentId,
        DateTime now)
    {
        // Idempotent retry check via ClientEventId
        if (request.ClientEventId.HasValue)
        {
            var existingByClientId = await _db.ExamActivityLogs
                .AsNoTracking()
                .FirstOrDefaultAsync(al => al.ExamAttemptId == attempt.Id && al.ClientEventId == request.ClientEventId.Value);

            if (existingByClientId is not null)
            {
                return new ActivityLogResponseDto
                {
                    Id = existingByClientId.Id,
                    ExamAttemptId = attempt.Id,
                    EventType = existingByClientId.EventType,
                    ClientEventId = existingByClientId.ClientEventId,
                    DurationSeconds = existingByClientId.DurationSeconds,
                    Details = existingByClientId.Details,
                    OccurredAtUtc = existingByClientId.OccurredAtUtc,
                    Suppressed = true
                };
            }
        }

        // Duplicate suppression within cooldown window
        var cooldownCutoff = now.AddSeconds(-DuplicateCooldownSeconds);
        var recentDuplicate = await _db.ExamActivityLogs
            .AnyAsync(al => al.ExamAttemptId == attempt.Id
                            && al.EventType == request.EventType
                            && al.OccurredAtUtc >= cooldownCutoff);

        if (recentDuplicate)
        {
            return new ActivityLogResponseDto
            {
                Id = null,
                ExamAttemptId = attempt.Id,
                EventType = request.EventType,
                ClientEventId = request.ClientEventId,
                DurationSeconds = request.DurationSeconds,
                Details = sanitizedDetails,
                OccurredAtUtc = now,
                Suppressed = true
            };
        }

        var existingCount = await _db.ExamActivityLogs
            .CountAsync(al => al.ExamAttemptId == attempt.Id);

        if (existingCount >= MaxEventsPerAttempt)
        {
            throw new TooManyRequestsException("Maximum activity log limit reached for this attempt.");
        }

        var entry = new ExamActivityLog
        {
            ExamAttemptId = attempt.Id,
            ExaminationId = attempt.ExaminationId,
            StudentId = studentId,
            EventType = request.EventType,
            ClientEventId = request.ClientEventId,
            DurationSeconds = request.DurationSeconds,
            Details = sanitizedDetails,
            OccurredAtUtc = now
        };

        _db.ExamActivityLogs.Add(entry);

        return new ActivityLogResponseDto
        {
            Id = entry.Id,
            ExamAttemptId = entry.ExamAttemptId,
            EventType = entry.EventType,
            ClientEventId = entry.ClientEventId,
            DurationSeconds = entry.DurationSeconds,
            Details = entry.Details,
            OccurredAtUtc = entry.OccurredAtUtc,
            Suppressed = false
        };
    }

    private async Task<Examination> EnsureCanReviewExaminationAsync(
        Guid examinationId,
        Guid currentUserId,
        UserRole currentRole)
    {
        var exam = await _db.Examinations
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == examinationId)
            ?? throw new NotFoundException($"Examination '{examinationId}' was not found.");

        if (currentRole != UserRole.Admin && exam.CreatedByUserId != currentUserId)
        {
            throw new ForbiddenException("You do not have permission to view activity logs for this examination.");
        }

        return exam;
    }

    private static string? SanitizeText(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var cleaned = new string(value.Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (cleaned.Length == 0)
        {
            return null;
        }

        return cleaned.Length <= maxLength ? cleaned : cleaned[..maxLength];
    }

    /// <summary>
    /// Escapes CSV cells and neutralizes spreadsheet formula injection (=, +, -, @).
    /// </summary>
    private static string EscapeCsv(string value)
    {
        var safe = value;
        if (safe.Length > 0 && (safe[0] == '=' || safe[0] == '+' || safe[0] == '-' || safe[0] == '@'))
        {
            safe = "'" + safe;
        }

        if (safe.Contains('"') || safe.Contains(',') || safe.Contains('\n') || safe.Contains('\r'))
        {
            safe = "\"" + safe.Replace("\"", "\"\"") + "\"";
        }

        return safe;
    }
}
