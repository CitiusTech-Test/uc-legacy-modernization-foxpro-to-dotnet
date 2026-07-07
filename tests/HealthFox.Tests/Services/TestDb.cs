using HealthFox.Application.Services;
using HealthFox.Infrastructure.Data;
using HealthFox.Infrastructure.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace HealthFox.Tests.Services;

/// <summary>
/// Spins up a fully wired service stack over an isolated in-memory SQLite
/// database (schema + synthetic seed), exercising repositories, EF Core, and
/// the application services together. Dispose closes the connection and drops
/// the database.
/// </summary>
public sealed class TestDb : IDisposable
{
    private readonly SqliteConnection _connection;
    public HealthFoxDbContext Db { get; }

    public TestDb(bool seed = true)
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<HealthFoxDbContext>()
            .UseSqlite(_connection)
            .Options;

        Db = new HealthFoxDbContext(options);
        Db.Database.EnsureCreated();
        if (seed)
            DataSeeder.SeedAsync(Db).GetAwaiter().GetResult();
    }

    private UnitOfWork Uow => new(Db);
    public PatientService Patients => new(new PatientRepository(Db), new PayerRepository(Db), Uow);
    public BillingService Billing => new(
        new BillingRepository(Db), new PatientRepository(Db),
        new ServiceCodeRepository(Db), new PayerRepository(Db), Uow);

    public AppointmentService Appointments => new(
        new AppointmentRepository(Db), new PatientRepository(Db),
        new ProviderRepository(Db), new ServiceCodeRepository(Db), Billing, Uow);

    public ReportService Reports => new(
        new AppointmentRepository(Db), new ProviderRepository(Db),
        new PatientRepository(Db), new BillingRepository(Db));

    public void Dispose()
    {
        Db.Dispose();
        _connection.Dispose();
    }
}
