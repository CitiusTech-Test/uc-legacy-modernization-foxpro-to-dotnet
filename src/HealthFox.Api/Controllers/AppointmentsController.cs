using HealthFox.Application.Dtos;
using HealthFox.Application.Services;
using HealthFox.Domain.Enums;
using HealthFox.Domain.Rules;
using Microsoft.AspNetCore.Mvc;

namespace HealthFox.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AppointmentsController : ControllerBase
{
    private readonly AppointmentService _appointments;

    public AppointmentsController(AppointmentService appointments) => _appointments = appointments;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AppointmentDto>>> GetAll(CancellationToken ct)
        => Ok(await _appointments.GetAllAsync(ct));

    /// <summary>Book a new appointment (BR-17/BR-18).</summary>
    [HttpPost]
    public async Task<ActionResult<AppointmentDto>> Book([FromBody] BookAppointmentRequest req, CancellationToken ct)
    {
        var result = await _appointments.BookAsync(req, ct);
        return result.Success ? Ok(result.Value) : BadRequest(new { error = result.Error });
    }

    /// <summary>Advance an appointment's status (BR-15); Completed auto-posts the charge (BR-19).</summary>
    [HttpPost("{apptId}/status/{status}")]
    public async Task<ActionResult<AppointmentDto>> SetStatus(string apptId, AppointmentStatus status, CancellationToken ct)
    {
        var result = await _appointments.SetStatusAsync(apptId, status, ct);
        return result.Success ? Ok(result.Value) : BadRequest(new { error = result.Error });
    }

    /// <summary>Cancel or mark no-show, returning any fee assessed (BR-20).</summary>
    [HttpPost("{apptId}/cancel")]
    public async Task<ActionResult<object>> Cancel(string apptId, [FromQuery] CancellationReason reason, CancellationToken ct)
    {
        var result = await _appointments.CancelAsync(apptId, reason, ct);
        return result.Success ? Ok(new { fee = result.Value }) : BadRequest(new { error = result.Error });
    }
}
