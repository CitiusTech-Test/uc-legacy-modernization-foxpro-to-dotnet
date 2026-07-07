using HealthFox.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace HealthFox.Application;

/// <summary>Registers the application-layer services (use-cases).</summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddScoped<PatientService>();
        services.AddScoped<BillingService>();
        services.AddScoped<AppointmentService>();
        services.AddScoped<ReportService>();
        services.AddScoped<ReferenceService>();
        return services;
    }
}
