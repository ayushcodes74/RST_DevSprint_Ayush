using ExamSphere.Api.DTOs.Attempts;
using ExamSphere.Api.Models;

namespace ExamSphere.Api.Services;

public interface IAttemptService
{
    Task<ExamAttemptDto> StartAttemptAsync(Guid examinationId, Guid studentId);
    Task<ExamAttemptDto> GetActiveAttemptByExamAsync(Guid examinationId, Guid studentId);
    Task<ExamAttemptDto> GetAttemptAsync(Guid attemptId, Guid studentId);
    Task<SavedAnswerDto> SaveAnswerAsync(Guid attemptId, SaveAnswerRequestDto request, Guid studentId);
    Task<IReadOnlyList<SavedAnswerDto>> GetSavedAnswersAsync(Guid attemptId, Guid studentId);
    Task<AttemptResultDto> SubmitAttemptAsync(Guid attemptId, Guid studentId);
    Task<AttemptResultDto> GetAttemptResultAsync(Guid attemptId, Guid studentId);
    Task<IReadOnlyList<AttemptResultDto>> GetMyResultsAsync(Guid studentId);
    Task<IReadOnlyList<ExamResultSummaryDto>> GetExaminationResultsAsync(Guid examinationId, Guid currentUserId, UserRole currentRole);
    Task<int> FinalizeExpiredAttemptsAsync(CancellationToken cancellationToken = default);
}
