using HealthFox.Application.Dtos;
using HealthFox.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace HealthFox.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ReferenceController : ControllerBase
{
    private readonly ReferenceService _reference;

    public ReferenceController(ReferenceService reference) => _reference = reference;

    [HttpGet("providers")]
    public async Task<ActionResult<IReadOnlyList<ProviderDto>>> Providers(CancellationToken ct)
        => Ok(await _reference.GetProvidersAsync(ct));

    [HttpGet("services")]
    public async Task<ActionResult<IReadOnlyList<ServiceCodeDto>>> Services(CancellationToken ct)
        => Ok(await _reference.GetServicesAsync(ct));
}
