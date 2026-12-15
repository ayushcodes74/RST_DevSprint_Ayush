using ExamSphere.Api.DTOs.Auth;

namespace ExamSphere.Api.Services;

public interface IAuthService
{
    Task<LoginResponseDto?> LoginAsync(LoginRequestDto request);
}
