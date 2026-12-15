using ExamSphere.Api.DTOs;
using ExamSphere.Api.DTOs.Auth;
using ExamSphere.Api.DTOs.Examinations;
using ExamSphere.Api.Extensions;
using ExamSphere.Api.Models;
using ExamSphere.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExamSphere.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ExaminationsController : ControllerBase
{
    private readonly IExaminationService _examinationService;

    public ExaminationsController(IExaminationService examinationService)
    {
        _examinationService = examinationService;
    }

    [HttpGet]
    [Authorize(Roles = $"{nameof(UserRole.Admin)},{nameof(UserRole.Examiner)}")]
    [ProducesResponseType(typeof(IReadOnlyList<ExaminationSummaryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ExaminationSummaryDto>>> GetAll()
    {
        var exams = await _examinationService.GetAllAsync(User.GetUserId(), User.GetUserRole());
        return Ok(exams);
    }

    [HttpGet("{id:guid}")]
    [Authorize(Roles = $"{nameof(UserRole.Admin)},{nameof(UserRole.Examiner)}")]
    [ProducesResponseType(typeof(ExaminationDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ExaminationDetailDto>> GetById(Guid id)
    {
        var exam = await _examinationService.GetByIdAsync(id, User.GetUserId(), User.GetUserRole());
        return Ok(exam);
    }

    [HttpPost]
    [Authorize(Roles = $"{nameof(UserRole.Admin)},{nameof(UserRole.Examiner)}")]
    [ProducesResponseType(typeof(ExaminationDetailDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ExaminationDetailDto>> Create([FromBody] CreateExaminationRequestDto request)
    {
        var created = await _examinationService.CreateAsync(request, User.GetUserId(), User.GetUserRole());
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = $"{nameof(UserRole.Admin)},{nameof(UserRole.Examiner)}")]
    [ProducesResponseType(typeof(ExaminationDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ExaminationDetailDto>> Update(Guid id, [FromBody] UpdateExaminationRequestDto request)
    {
        var updated = await _examinationService.UpdateAsync(id, request, User.GetUserId(), User.GetUserRole());
        return Ok(updated);
    }

    [HttpPatch("{id:guid}/publish")]
    [Authorize(Roles = $"{nameof(UserRole.Admin)},{nameof(UserRole.Examiner)}")]
    [ProducesResponseType(typeof(ExaminationDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ExaminationDetailDto>> SetPublished(
        Guid id,
        [FromBody] PublishExaminationRequestDto request)
    {
        var updated = await _examinationService.SetPublishedAsync(
            id,
            request.IsPublished,
            User.GetUserId(),
            User.GetUserRole());

        return Ok(updated);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = $"{nameof(UserRole.Admin)},{nameof(UserRole.Examiner)}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id)
    {
        await _examinationService.DeleteAsync(id, User.GetUserId(), User.GetUserRole());
        return NoContent();
    }

    [HttpPost("{id:guid}/assignments")]
    [Authorize(Roles = $"{nameof(UserRole.Admin)},{nameof(UserRole.Examiner)}")]
    [ProducesResponseType(typeof(IReadOnlyList<ExamAssignmentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<ExamAssignmentDto>>> AssignStudents(
        Guid id,
        [FromBody] AssignStudentsRequestDto request)
    {
        var assignments = await _examinationService.AssignStudentsAsync(
            id,
            request,
            User.GetUserId(),
            User.GetUserRole());

        return Ok(assignments);
    }

    [HttpDelete("{id:guid}/assignments/{studentId:guid}")]
    [Authorize(Roles = $"{nameof(UserRole.Admin)},{nameof(UserRole.Examiner)}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UnassignStudent(Guid id, Guid studentId)
    {
        await _examinationService.UnassignStudentAsync(
            id,
            studentId,
            User.GetUserId(),
            User.GetUserRole());

        return NoContent();
    }

    /// <summary>
    /// Student-facing endpoint: lists published examinations assigned to the logged-in student.
    /// </summary>
    [HttpGet("assigned")]
    [Authorize(Roles = nameof(UserRole.Student))]
    [ProducesResponseType(typeof(IReadOnlyList<ExaminationSummaryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ExaminationSummaryDto>>> GetAssignedForStudent()
    {
        var exams = await _examinationService.GetAssignedForStudentAsync(User.GetUserId());
        return Ok(exams);
    }

    /// <summary>
    /// Student-facing endpoint: returns an assigned published examination paper without CorrectOption.
    /// </summary>
    [HttpGet("{id:guid}/paper")]
    [Authorize(Roles = nameof(UserRole.Student))]
    [ProducesResponseType(typeof(StudentExamPaperDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StudentExamPaperDto>> GetStudentPaper(Guid id)
    {
        var paper = await _examinationService.GetStudentExamPaperAsync(id, User.GetUserId());
        return Ok(paper);
    }

    /// <summary>
    /// Lists active Student accounts so Examiners and Admins can assign them to examinations.
    /// </summary>
    [HttpGet("students")]
    [Authorize(Roles = $"{nameof(UserRole.Admin)},{nameof(UserRole.Examiner)}")]
    [ProducesResponseType(typeof(IReadOnlyList<UserSummaryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<UserSummaryDto>>> GetActiveStudents()
    {
        var students = await _examinationService.GetActiveStudentsAsync();
        return Ok(students);
    }
}
