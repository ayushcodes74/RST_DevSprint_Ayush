using ExamSphere.Api.DTOs.Users;
using ExamSphere.Api.Models;

namespace ExamSphere.Api.Services;

public interface IUserService
{
    Task<IReadOnlyList<AdminUserDto>> GetAllAsync(UserRole? roleFilter = null, bool? isActiveFilter = null);
    Task<AdminUserDto> GetByIdAsync(Guid id);
    Task<AdminUserDto> CreateAsync(CreateUserRequestDto request);
    Task<AdminUserDto> UpdateAsync(Guid id, UpdateUserRequestDto request, Guid currentAdminId);
    Task<AdminUserDto> SetActiveStatusAsync(Guid id, bool isActive, Guid currentAdminId);
}
