using HealthFox.Application.Abstractions;
using HealthFox.Application.Dtos;

namespace HealthFox.Application.Services;

/// <summary>Read-only reference data (providers, services) for the UI/API.</summary>
public class ReferenceService
{
    private readonly IProviderRepository _providers;
    private readonly IServiceCodeRepository _services;

    public ReferenceService(IProviderRepository providers, IServiceCodeRepository services)
    {
        _providers = providers;
        _services = services;
    }

    public async Task<IReadOnlyList<ProviderDto>> GetProvidersAsync(CancellationToken ct = default)
        => (await _providers.GetAllAsync(ct))
            .Select(p => new ProviderDto(p.Npi, p.LastName, p.FirstName, p.Specialty, p.Active))
            .ToList();

    public async Task<IReadOnlyList<ServiceCodeDto>> GetServicesAsync(CancellationToken ct = default)
        => (await _services.GetAllAsync(ct))
            .Select(s => new ServiceCodeDto(s.Code, s.Description, s.BaseFee, s.Taxable, s.Specialty))
            .ToList();
}
