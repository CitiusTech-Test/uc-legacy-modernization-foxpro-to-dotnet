using HealthFox.Application.Abstractions;
using HealthFox.Infrastructure.Data;
using HealthFox.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace HealthFox.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Registers EF Core (SQLite by default) plus the repository/unit-of-work
    /// implementations. Swap the provider here (e.g. UseSqlServer) to target a
    /// production RDBMS — the rest of the stack is provider-agnostic.
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        var conn = config.GetConnectionString("HealthFox")
                   ?? "Data Source=healthfox.db";
        services.AddDbContext<HealthFoxDbContext>(opt => opt.UseSqlite(conn));

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IPatientRepository, PatientRepository>();
        services.AddScoped<IProviderRepository, ProviderRepository>();
        services.AddScoped<IServiceCodeRepository, ServiceCodeRepository>();
        services.AddScoped<IPayerRepository, PayerRepository>();
        services.AddScoped<IAppointmentRepository, AppointmentRepository>();
        services.AddScoped<IBillingRepository, BillingRepository>();
        return services;
    }

    /// <summary>Ensures the schema exists and seeds synthetic demo data if empty.</summary>
    public static async Task InitializeDatabaseAsync(this IServiceProvider provider, CancellationToken ct = default)
    {
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HealthFoxDbContext>();
        await db.Database.EnsureCreatedAsync(ct);
        await DataSeeder.SeedAsync(db, ct);
    }
}
