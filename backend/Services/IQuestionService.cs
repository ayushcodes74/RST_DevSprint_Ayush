using ExamSphere.Api.DTOs.Questions;
using ExamSphere.Api.Models;

namespace ExamSphere.Api.Services;

public interface IQuestionService
{
    Task<IReadOnlyList<QuestionResponseDto>> GetAllAsync(Guid? subjectId, Guid currentUserId, UserRole currentRole);
    Task<QuestionResponseDto> GetByIdAsync(Guid id, Guid currentUserId, UserRole currentRole);
    Task<QuestionResponseDto> CreateAsync(CreateQuestionRequestDto request, Guid currentUserId);
    Task<QuestionResponseDto> UpdateAsync(Guid id, UpdateQuestionRequestDto request, Guid currentUserId, UserRole currentRole);
    Task DeleteAsync(Guid id, Guid currentUserId, UserRole currentRole);
}
