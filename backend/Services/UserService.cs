using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs.Users;
using ExamSphere.Api.Exceptions;
using ExamSphere.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

public class UserService : IUserService
{
    private readonly AppDbContext _db;
    private readonly IPasswordHasher<User> _passwordHasher;

    public UserService(AppDbContext db, IPasswordHasher<User> passwordHasher)
    {
        _db = db;
        _passwordHasher = passwordHasher;
    }

    public async Task<IReadOnlyList<AdminUserDto>> GetAllAsync(
        UserRole? roleFilter = null,
        bool? isActiveFilter = null)
    {
        var query = _db.Users.AsNoTracking().AsQueryable();

        if (roleFilter.HasValue)
        {
            query = query.Where(u => u.Role == roleFilter.Value);
        }

        if (isActiveFilter.HasValue)
        {
            query = query.Where(u => u.IsActive == isActiveFilter.Value);
        }

        return await query
            .OrderBy(u => u.Role)
            .ThenBy(u => u.FullName)
            .Select(u => MapToDto(u))
            .ToListAsync();
    }

    public async Task<AdminUserDto> GetByIdAsync(Guid id)
    {
        var user = await _db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == id)
            ?? throw new NotFoundException($"User '{id}' was not found.");

        return MapToDto(user);
    }

    public async Task<AdminUserDto> CreateAsync(CreateUserRequestDto request)
    {
        if (!Enum.IsDefined(request.Role))
        {
            throw new BadRequestException("Invalid user role.");
        }

        var fullName = request.FullName.Trim();
        if (string.IsNullOrWhiteSpace(fullName))
        {
            throw new BadRequestException("Full name is required.");
        }

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var exists = await _db.Users.AnyAsync(u => u.Email == normalizedEmail);
        if (exists)
        {
            throw new ConflictException($"A user with email '{normalizedEmail}' already exists.");
        }

        var user = new User
        {
            FullName = fullName,
            Email = normalizedEmail,
            Role = request.Role,
            IsActive = request.IsActive
        };
        user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);

        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        return MapToDto(user);
    }

    public async Task<AdminUserDto> UpdateAsync(Guid id, UpdateUserRequestDto request, Guid currentAdminId)
    {
        if (!Enum.IsDefined(request.Role))
        {
            throw new BadRequestException("Invalid user role.");
        }

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == id)
            ?? throw new NotFoundException($"User '{id}' was not found.");

        if (user.Id == currentAdminId && request.Role != UserRole.Admin)
        {
            throw new BadRequestException("You cannot remove your own Admin role.");
        }

        var fullName = request.FullName.Trim();
        if (string.IsNullOrWhiteSpace(fullName))
        {
            throw new BadRequestException("Full name is required.");
        }

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var duplicateEmail = await _db.Users
            .AnyAsync(u => u.Email == normalizedEmail && u.Id != id);

        if (duplicateEmail)
        {
            throw new ConflictException($"A user with email '{normalizedEmail}' already exists.");
        }

        user.FullName = fullName;
        user.Email = normalizedEmail;
        user.Role = request.Role;

        if (!string.IsNullOrWhiteSpace(request.Password))
        {
            user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);
        }

        await _db.SaveChangesAsync();
        return MapToDto(user);
    }

    public async Task<AdminUserDto> SetActiveStatusAsync(Guid id, bool isActive, Guid currentAdminId)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == id)
            ?? throw new NotFoundException($"User '{id}' was not found.");

        if (user.Id == currentAdminId && !isActive)
        {
            throw new BadRequestException("You cannot deactivate your own Admin account.");
        }

        user.IsActive = isActive;
        await _db.SaveChangesAsync();

        return MapToDto(user);
    }

    private static AdminUserDto MapToDto(User user) => new()
    {
        Id = user.Id,
        FullName = user.FullName,
        Email = user.Email,
        Role = user.Role,
        IsActive = user.IsActive,
        CreatedAtUtc = user.CreatedAtUtc
    };
}
