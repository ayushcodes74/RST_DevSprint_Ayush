using ExamSphere.Api.DTOs.Subjects;

namespace ExamSphere.Api.Services;

public interface ISubjectService
{
    Task<IReadOnlyList<SubjectResponseDto>> GetAllAsync();
    Task<SubjectResponseDto> GetByIdAsync(Guid id);
    Task<SubjectResponseDto> CreateAsync(CreateSubjectRequestDto request);
    Task<SubjectResponseDto> UpdateAsync(Guid id, UpdateSubjectRequestDto request);
    Task DeleteAsync(Guid id);
}
