using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs.Subjects;
using ExamSphere.Api.Exceptions;
using ExamSphere.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

public class SubjectService : ISubjectService
{
    private readonly AppDbContext _db;

    public SubjectService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<SubjectResponseDto>> GetAllAsync()
    {
        return await _db.Subjects
            .AsNoTracking()
            .OrderBy(s => s.Name)
            .Select(s => MapToDto(s))
            .ToListAsync();
    }

    public async Task<SubjectResponseDto> GetByIdAsync(Guid id)
    {
        var subject = await _db.Subjects
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == id)
            ?? throw new NotFoundException($"Subject '{id}' was not found.");

        return MapToDto(subject);
    }

    public async Task<SubjectResponseDto> CreateAsync(CreateSubjectRequestDto request)
    {
        var normalizedCode = request.Code.Trim().ToUpperInvariant();
        var exists = await _db.Subjects.AnyAsync(s => s.Code == normalizedCode);
        if (exists)
        {
            throw new ConflictException($"A subject with code '{normalizedCode}' already exists.");
        }

        var subject = new Subject
        {
            Name = request.Name.Trim(),
            Code = normalizedCode,
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim()
        };

        _db.Subjects.Add(subject);
        await _db.SaveChangesAsync();

        return MapToDto(subject);
    }

    public async Task<SubjectResponseDto> UpdateAsync(Guid id, UpdateSubjectRequestDto request)
    {
        var subject = await _db.Subjects.FirstOrDefaultAsync(s => s.Id == id)
            ?? throw new NotFoundException($"Subject '{id}' was not found.");

        var normalizedCode = request.Code.Trim().ToUpperInvariant();
        var duplicateCode = await _db.Subjects
            .AnyAsync(s => s.Code == normalizedCode && s.Id != id);

        if (duplicateCode)
        {
            throw new ConflictException($"A subject with code '{normalizedCode}' already exists.");
        }

        subject.Name = request.Name.Trim();
        subject.Code = normalizedCode;
        subject.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();

        await _db.SaveChangesAsync();
        return MapToDto(subject);
    }

    public async Task DeleteAsync(Guid id)
    {
        var subject = await _db.Subjects.FirstOrDefaultAsync(s => s.Id == id)
            ?? throw new NotFoundException($"Subject '{id}' was not found.");

        var inUse = await _db.Questions.AnyAsync(q => q.SubjectId == id)
            || await _db.Examinations.AnyAsync(e => e.SubjectId == id);

        if (inUse)
        {
            throw new ConflictException("Cannot delete a subject that is referenced by existing questions or examinations.");
        }

        _db.Subjects.Remove(subject);
        await _db.SaveChangesAsync();
    }

    private static SubjectResponseDto MapToDto(Subject subject) => new()
    {
        Id = subject.Id,
        Name = subject.Name,
        Code = subject.Code,
        Description = subject.Description,
        CreatedAtUtc = subject.CreatedAtUtc
    };
}
