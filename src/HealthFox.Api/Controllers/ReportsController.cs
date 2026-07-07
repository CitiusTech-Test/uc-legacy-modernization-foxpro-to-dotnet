using HealthFox.Application.Dtos;
using HealthFox.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace HealthFox.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ReportsController : ControllerBase
{
    private readonly ReportService _reports;

    public ReportsController(ReportService reports) => _reports = reports;

    /// <summary>Daily schedule report (BR-21).</summary>
    [HttpGet("schedule")]
    public async Task<ActionResult<IReadOnlyList<ScheduleRowDto>>> Schedule([FromQuery] DateOnly date, CancellationToken ct)
        => Ok(await _reports.DailyScheduleAsync(date, ct));

    /// <summary>A/R aging summary (BR-22).</summary>
    [HttpGet("aging")]
    public async Task<ActionResult<IReadOnlyList<AgingRowDto>>> Aging([FromQuery] DateOnly? asOf, CancellationToken ct)
        => Ok(await _reports.AgingAsync(asOf, ct));
}
