using System.Security.Claims;
using ExamSphere.Api.Exceptions;
using ExamSphere.Api.Models;

namespace ExamSphere.Api.Extensions;

public static class ClaimsPrincipalExtensions
{
    public static Guid GetUserId(this ClaimsPrincipal user)
    {
        var raw = user.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(raw, out var userId))
        {
            throw new ForbiddenException("Invalid user identity claim.");
        }

        return userId;
    }

    public static UserRole GetUserRole(this ClaimsPrincipal user)
    {
        var raw = user.FindFirstValue(ClaimTypes.Role);
        if (!Enum.TryParse<UserRole>(raw, ignoreCase: true, out var role))
        {
            throw new ForbiddenException("Invalid user role claim.");
        }

        return role;
    }
}
