using HealthFox.Application.Abstractions;
using HealthFox.Domain.Entities;
using HealthFox.Domain.Enums;
using HealthFox.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace HealthFox.Infrastructure.Repositories;

public class UnitOfWork : IUnitOfWork
{
    private readonly HealthFoxDbContext _db;
    public UnitOfWork(HealthFoxDbContext db) => _db = db;
    public Task<int> SaveChangesAsync(CancellationToken ct = default) => _db.SaveChangesAsync(ct);
}

public class PatientRepository : IPatientRepository
{
    private readonly HealthFoxDbContext _db;
    public PatientRepository(HealthFoxDbContext db) => _db = db;

    public Task<Patient?> GetByMrnAsync(string mrn, CancellationToken ct = default)
        => _db.Patients.Include(p => p.Payer).FirstOrDefaultAsync(p => p.Mrn == mrn, ct);

    public async Task<IReadOnlyList<Patient>> GetAllAsync(CancellationToken ct = default)
        => await _db.Patients.Include(p => p.Payer).OrderBy(p => p.Mrn).ToListAsync(ct);

    public async Task<IReadOnlyList<string>> GetAllMrnsAsync(CancellationToken ct = default)
        => await _db.Patients.Select(p => p.Mrn).ToListAsync(ct);

    public async Task AddAsync(Patient patient, CancellationToken ct = default)
        => await _db.Patients.AddAsync(patient, ct);
}

public class ProviderRepository : IProviderRepository
{
    private readonly HealthFoxDbContext _db;
    public ProviderRepository(HealthFoxDbContext db) => _db = db;

    public Task<Provider?> GetByNpiAsync(string npi, CancellationToken ct = default)
        => _db.Providers.FirstOrDefaultAsync(p => p.Npi == npi, ct);

    public async Task<IReadOnlyList<Provider>> GetAllAsync(CancellationToken ct = default)
        => await _db.Providers.OrderBy(p => p.LastName).ToListAsync(ct);
}

public class ServiceCodeRepository : IServiceCodeRepository
{
    private readonly HealthFoxDbContext _db;
    public ServiceCodeRepository(HealthFoxDbContext db) => _db = db;

    public Task<ServiceCode?> GetByCodeAsync(string code, CancellationToken ct = default)
        => _db.ServiceCodes.FirstOrDefaultAsync(s => s.Code == code, ct);

    public async Task<IReadOnlyList<ServiceCode>> GetAllAsync(CancellationToken ct = default)
        => await _db.ServiceCodes.OrderBy(s => s.Code).ToListAsync(ct);
}

public class PayerRepository : IPayerRepository
{
    private readonly HealthFoxDbContext _db;
    public PayerRepository(HealthFoxDbContext db) => _db = db;

    public Task<Payer?> GetByCodeAsync(string code, CancellationToken ct = default)
        => _db.Payers.FirstOrDefaultAsync(p => p.Code == code, ct);

    public Task<bool> ExistsAsync(string code, CancellationToken ct = default)
        => _db.Payers.AnyAsync(p => p.Code == code, ct);
}

public class AppointmentRepository : IAppointmentRepository
{
    private readonly HealthFoxDbContext _db;
    public AppointmentRepository(HealthFoxDbContext db) => _db = db;

    public Task<Appointment?> GetByApptIdAsync(string apptId, CancellationToken ct = default)
        => _db.Appointments.Include(a => a.Patient).Include(a => a.Provider)
            .FirstOrDefaultAsync(a => a.ApptId == apptId, ct);

    public async Task<IReadOnlyList<Appointment>> GetAllAsync(CancellationToken ct = default)
        => await _db.Appointments.Include(a => a.Patient).Include(a => a.Provider)
            .OrderBy(a => a.Date).ThenBy(a => a.Time).ToListAsync(ct);

    public async Task<IReadOnlyList<string>> GetAllApptIdsAsync(CancellationToken ct = default)
        => await _db.Appointments.Select(a => a.ApptId).ToListAsync(ct);

    public async Task<IReadOnlyList<Appointment>> GetProviderDayAsync(string npi, DateOnly date, CancellationToken ct = default)
        => await _db.Appointments.Where(a => a.ProviderNpi == npi && a.Date == date).ToListAsync(ct);

    public async Task<IReadOnlyList<Appointment>> GetScheduleAsync(DateOnly date, CancellationToken ct = default)
        => await _db.Appointments.Where(a => a.Date == date).ToListAsync(ct);

    public async Task AddAsync(Appointment appointment, CancellationToken ct = default)
        => await _db.Appointments.AddAsync(appointment, ct);
}

public class BillingRepository : IBillingRepository
{
    private readonly HealthFoxDbContext _db;
    public BillingRepository(HealthFoxDbContext db) => _db = db;

    public async Task<IReadOnlyList<string>> GetAllBillIdsAsync(CancellationToken ct = default)
        => await _db.Charges.Select(c => c.BillId).ToListAsync(ct);

    public Task<bool> ExistsPostedAsync(string mrn, string apptId, string serviceCode, CancellationToken ct = default)
        => _db.Charges.AnyAsync(c =>
            c.PatientMrn == mrn && c.ApptId == apptId &&
            c.ServiceCode == serviceCode && c.Posted, ct);

    public async Task<IReadOnlyList<BillingCharge>> GetOpenForPatientAsync(string mrn, CancellationToken ct = default)
        => await _db.Charges
            .Where(c => c.PatientMrn == mrn && c.Status == ChargeStatus.Open)
            .OrderBy(c => c.BillId).ToListAsync(ct);

    public async Task<IReadOnlyList<BillingCharge>> GetAllOpenAsync(CancellationToken ct = default)
        => await _db.Charges.Where(c => c.Status == ChargeStatus.Open).ToListAsync(ct);

    public async Task<IReadOnlyList<BillingCharge>> GetForPatientAsync(string mrn, CancellationToken ct = default)
        => await _db.Charges.Where(c => c.PatientMrn == mrn).OrderBy(c => c.BillId).ToListAsync(ct);

    public async Task AddAsync(BillingCharge charge, CancellationToken ct = default)
        => await _db.Charges.AddAsync(charge, ct);
}
