using ExamSphere.Api.DTOs.Monitoring;
using ExamSphere.Api.Models;

namespace ExamSphere.Api.Services;

public interface IMonitoringService
{
    Task<ActivityLogResponseDto> LogEventAsync(Guid attemptId, LogActivityEventRequestDto request, Guid studentId);
    Task<IReadOnlyList<ActivityLogResponseDto>> LogBatchAsync(Guid attemptId, BatchLogActivityRequestDto request, Guid studentId);
    Task<PagedActivityLogsDto> GetExaminationActivityLogsAsync(Guid examinationId, ActivityLogFilterDto filter, Guid currentUserId, UserRole currentRole);
    Task<ExamActivitySummaryDto> GetExaminationActivitySummaryAsync(Guid examinationId, Guid currentUserId, UserRole currentRole);
    Task<ExamActivityLogItemDto> ReviewActivityLogAsync(Guid examinationId, Guid logId, ReviewActivityLogRequestDto request, Guid currentUserId, UserRole currentRole);
    Task<(string FileName, string CsvContent)> ExportExaminationActivityCsvAsync(Guid examinationId, Guid currentUserId, UserRole currentRole);
}
