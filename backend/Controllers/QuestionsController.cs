using ExamSphere.Api.DTOs;
using ExamSphere.Api.DTOs.Questions;
using ExamSphere.Api.Extensions;
using ExamSphere.Api.Models;
using ExamSphere.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExamSphere.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = $"{nameof(UserRole.Admin)},{nameof(UserRole.Examiner)}")]
public class QuestionsController : ControllerBase
{
    private readonly IQuestionService _questionService;

    public QuestionsController(IQuestionService questionService)
    {
        _questionService = questionService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<QuestionResponseDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<QuestionResponseDto>>> GetAll([FromQuery] Guid? subjectId)
    {
        var questions = await _questionService.GetAllAsync(
            subjectId,
            User.GetUserId(),
            User.GetUserRole());

        return Ok(questions);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(QuestionResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<QuestionResponseDto>> GetById(Guid id)
    {
        var question = await _questionService.GetByIdAsync(
            id,
            User.GetUserId(),
            User.GetUserRole());

        return Ok(question);
    }

    [HttpPost]
    [ProducesResponseType(typeof(QuestionResponseDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<QuestionResponseDto>> Create([FromBody] CreateQuestionRequestDto request)
    {
        var created = await _questionService.CreateAsync(request, User.GetUserId());
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(QuestionResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<QuestionResponseDto>> Update(Guid id, [FromBody] UpdateQuestionRequestDto request)
    {
        var updated = await _questionService.UpdateAsync(
            id,
            request,
            User.GetUserId(),
            User.GetUserRole());

        return Ok(updated);
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid id)
    {
        await _questionService.DeleteAsync(id, User.GetUserId(), User.GetUserRole());
        return NoContent();
    }
}
