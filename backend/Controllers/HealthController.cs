using ExamSphere.Api.DTOs;
using ExamSphere.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace ExamSphere.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class HealthController : ControllerBase
{
    private readonly IHealthService _healthService;

    public HealthController(IHealthService healthService)
    {
        _healthService = healthService;
    }

    /// <summary>
    /// Confirms that the ExamSphere API is up and responding.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(HealthStatusDto), StatusCodes.Status200OK)]
    public ActionResult<HealthStatusDto> Get()
    {
        var status = _healthService.GetHealthStatus();
        return Ok(status);
    }
}
