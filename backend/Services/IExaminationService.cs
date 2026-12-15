using ExamSphere.Api.DTOs.Auth;
using ExamSphere.Api.DTOs.Examinations;
using ExamSphere.Api.Models;

namespace ExamSphere.Api.Services;

public interface IExaminationService
{
    Task<IReadOnlyList<ExaminationSummaryDto>> GetAllAsync(Guid currentUserId, UserRole currentRole);
    Task<ExaminationDetailDto> GetByIdAsync(Guid id, Guid currentUserId, UserRole currentRole);
    Task<ExaminationDetailDto> CreateAsync(CreateExaminationRequestDto request, Guid currentUserId, UserRole currentRole);
    Task<ExaminationDetailDto> UpdateAsync(Guid id, UpdateExaminationRequestDto request, Guid currentUserId, UserRole currentRole);
    Task<ExaminationDetailDto> SetPublishedAsync(Guid id, bool isPublished, Guid currentUserId, UserRole currentRole);
    Task DeleteAsync(Guid id, Guid currentUserId, UserRole currentRole);
    Task<IReadOnlyList<ExamAssignmentDto>> AssignStudentsAsync(Guid id, AssignStudentsRequestDto request, Guid currentUserId, UserRole currentRole);
    Task UnassignStudentAsync(Guid id, Guid studentId, Guid currentUserId, UserRole currentRole);
    Task<IReadOnlyList<ExaminationSummaryDto>> GetAssignedForStudentAsync(Guid studentId);
    Task<StudentExamPaperDto> GetStudentExamPaperAsync(Guid id, Guid studentId);
    Task<IReadOnlyList<UserSummaryDto>> GetActiveStudentsAsync();
}
