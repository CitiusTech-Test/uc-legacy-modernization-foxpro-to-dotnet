using HealthFox.Application.Dtos;
using HealthFox.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace HealthFox.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class BillingController : ControllerBase
{
    private readonly BillingService _billing;

    public BillingController(BillingService billing) => _billing = billing;

    /// <summary>Preview a charge breakdown without posting (BR-06..BR-10).</summary>
    [HttpGet("preview")]
    public async Task<ActionResult<ChargePreviewDto>> Preview(
        [FromQuery] string mrn, [FromQuery] string serviceCode, CancellationToken ct)
    {
        var result = await _billing.PreviewAsync(mrn, serviceCode, ct);
        return result.Success ? Ok(result.Value) : BadRequest(new { error = result.Error });
    }

    /// <summary>Post a charge and add it to the patient's balance (BR-11/BR-12).</summary>
    [HttpPost("charges")]
    public async Task<ActionResult<BillingChargeDto>> Post([FromBody] PostChargeRequest req, CancellationToken ct)
    {
        var result = await _billing.PostAsync(req, ct);
        return result.Success ? Ok(result.Value) : BadRequest(new { error = result.Error });
    }

    /// <summary>Apply a payment FIFO against open charges (BR-13).</summary>
    [HttpPost("payments")]
    public async Task<ActionResult<object>> Pay([FromBody] ApplyPaymentRequest req, CancellationToken ct)
    {
        var result = await _billing.ApplyPaymentAsync(req, ct);
        return result.Success ? Ok(new { applied = result.Value }) : BadRequest(new { error = result.Error });
    }
}
