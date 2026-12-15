using ExamSphere.Api.DTOs.Monitoring;
using ExamSphere.Api.Models;

namespace ExamSphere.Api.Services;

public interface IMonitoringService
{
    Task<ActivityLogResponseDto> LogEventAsync(Guid attemptId, LogActivityEventRequestDto request, Guid studentId);
    Task<IReadOnlyList<ExamActivityLogItemDto>> GetExaminationActivityLogsAsync(Guid examinationId, Guid currentUserId, UserRole currentRole);
    Task<ExamActivitySummaryDto> GetExaminationActivitySummaryAsync(Guid examinationId, Guid currentUserId, UserRole currentRole);
}
