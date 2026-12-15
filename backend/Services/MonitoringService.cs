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

        // Duplicate suppression within cooldown window
        var cooldownCutoff = now.AddSeconds(-DuplicateCooldownSeconds);
        var recentDuplicate = await _db.ExamActivityLogs
            .AsNoTracking()
            .AnyAsync(al => al.ExamAttemptId == attemptId
                            && al.EventType == request.EventType
                            && al.OccurredAtUtc >= cooldownCutoff);

        var sanitizedDetails = SanitizeDetails(request.Details);

        if (recentDuplicate)
        {
            await transaction.CommitAsync();
            return new ActivityLogResponseDto
            {
                Id = null,
                ExamAttemptId = attemptId,
                EventType = request.EventType,
                Details = sanitizedDetails,
                OccurredAtUtc = now,
                Suppressed = true
            };
        }

        // Rate limit per attempt to prevent event flooding
        var existingCount = await _db.ExamActivityLogs
            .AsNoTracking()
            .CountAsync(al => al.ExamAttemptId == attemptId);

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
            Details = sanitizedDetails,
            OccurredAtUtc = now
        };

        _db.ExamActivityLogs.Add(entry);
        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        return new ActivityLogResponseDto
        {
            Id = entry.Id,
            ExamAttemptId = entry.ExamAttemptId,
            EventType = entry.EventType,
            Details = entry.Details,
            OccurredAtUtc = entry.OccurredAtUtc,
            Suppressed = false
        };
    }

    public async Task<IReadOnlyList<ExamActivityLogItemDto>> GetExaminationActivityLogsAsync(
        Guid examinationId,
        Guid currentUserId,
        UserRole currentRole)
    {
        await EnsureCanReviewExaminationAsync(examinationId, currentUserId, currentRole);

        return await _db.ExamActivityLogs
            .AsNoTracking()
            .Where(al => al.ExaminationId == examinationId)
            .OrderByDescending(al => al.OccurredAtUtc)
            .Select(al => new ExamActivityLogItemDto
            {
                Id = al.Id,
                ExamAttemptId = al.ExamAttemptId,
                StudentId = al.StudentId,
                StudentName = al.Student.FullName,
                StudentEmail = al.Student.Email,
                EventType = al.EventType,
                Details = al.Details,
                OccurredAtUtc = al.OccurredAtUtc
            })
            .ToListAsync();
    }

    public async Task<ExamActivitySummaryDto> GetExaminationActivitySummaryAsync(
        Guid examinationId,
        Guid currentUserId,
        UserRole currentRole)
    {
        await EnsureCanReviewExaminationAsync(examinationId, currentUserId, currentRole);

        var logs = await _db.ExamActivityLogs
            .AsNoTracking()
            .Where(al => al.ExaminationId == examinationId)
            .Select(al => new
            {
                al.ExamAttemptId,
                al.StudentId,
                StudentName = al.Student.FullName,
                StudentEmail = al.Student.Email,
                al.EventType,
                al.OccurredAtUtc
            })
            .ToListAsync();

        var studentSummaries = logs
            .GroupBy(l => new { l.StudentId, l.StudentName, l.StudentEmail, l.ExamAttemptId })
            .Select(g => new StudentActivitySummaryDto
            {
                StudentId = g.Key.StudentId,
                StudentName = g.Key.StudentName,
                StudentEmail = g.Key.StudentEmail,
                ExamAttemptId = g.Key.ExamAttemptId,
                TotalEvents = g.Count(),
                EventCounts = g.GroupBy(x => x.EventType).ToDictionary(eg => eg.Key, eg => eg.Count()),
                LastEventAtUtc = g.Max(x => x.OccurredAtUtc)
            })
            .OrderByDescending(s => s.TotalEvents)
            .ToList();

        return new ExamActivitySummaryDto
        {
            ExaminationId = examinationId,
            TotalEvents = logs.Count,
            Students = studentSummaries
        };
    }

    private async Task EnsureCanReviewExaminationAsync(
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
    }

    /// <summary>
    /// Strips control characters (preventing log injection) and enforces max length on untrusted details.
    /// </summary>
    private static string? SanitizeDetails(string? details)
    {
        if (string.IsNullOrWhiteSpace(details))
        {
            return null;
        }

        var cleaned = new string(details.Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (cleaned.Length == 0)
        {
            return null;
        }

        return cleaned.Length <= 250 ? cleaned : cleaned[..250];
    }
}
