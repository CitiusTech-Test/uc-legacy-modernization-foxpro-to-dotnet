using HealthFox.Application.Dtos;
using HealthFox.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace HealthFox.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PatientsController : ControllerBase
{
    private readonly PatientService _patients;
    private readonly BillingService _billing;

    public PatientsController(PatientService patients, BillingService billing)
    {
        _patients = patients;
        _billing = billing;
    }

    /// <summary>List all patients.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PatientDto>>> GetAll(CancellationToken ct)
        => Ok(await _patients.GetAllAsync(ct));

    /// <summary>Get a single patient by MRN.</summary>
    [HttpGet("{mrn}")]
    public async Task<ActionResult<PatientDto>> Get(string mrn, CancellationToken ct)
    {
        var dto = await _patients.GetByMrnAsync(mrn, ct);
        return dto is null ? NotFound() : Ok(dto);
    }

    /// <summary>Get a patient's charges (with A/R aging bucket).</summary>
    [HttpGet("{mrn}/charges")]
    public async Task<ActionResult<IReadOnlyList<BillingChargeDto>>> GetCharges(string mrn, CancellationToken ct)
        => Ok(await _billing.GetForPatientAsync(mrn, ct));

    /// <summary>Create a new patient (validates and assigns an MRN).</summary>
    [HttpPost]
    public async Task<ActionResult<PatientDto>> Create([FromBody] CreatePatientRequest req, CancellationToken ct)
    {
        var result = await _patients.CreateAsync(req, ct);
        return result.Success
            ? CreatedAtAction(nameof(Get), new { mrn = result.Value!.Mrn }, result.Value)
            : BadRequest(new { error = result.Error });
    }
}
