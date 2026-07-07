using HealthFox.Domain.Entities;

namespace HealthFox.Application.Abstractions;

/// <summary>Persistence boundary. Implemented by EF Core in the Infrastructure layer.</summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}

public interface IPatientRepository
{
    Task<Patient?> GetByMrnAsync(string mrn, CancellationToken ct = default);
    Task<IReadOnlyList<Patient>> GetAllAsync(CancellationToken ct = default);
    Task<IReadOnlyList<string>> GetAllMrnsAsync(CancellationToken ct = default);
    Task AddAsync(Patient patient, CancellationToken ct = default);
}

public interface IProviderRepository
{
    Task<Provider?> GetByNpiAsync(string npi, CancellationToken ct = default);
    Task<IReadOnlyList<Provider>> GetAllAsync(CancellationToken ct = default);
}

public interface IServiceCodeRepository
{
    Task<ServiceCode?> GetByCodeAsync(string code, CancellationToken ct = default);
    Task<IReadOnlyList<ServiceCode>> GetAllAsync(CancellationToken ct = default);
}

public interface IPayerRepository
{
    Task<Payer?> GetByCodeAsync(string code, CancellationToken ct = default);
    Task<bool> ExistsAsync(string code, CancellationToken ct = default);
}

public interface IAppointmentRepository
{
    Task<Appointment?> GetByApptIdAsync(string apptId, CancellationToken ct = default);
    Task<IReadOnlyList<Appointment>> GetAllAsync(CancellationToken ct = default);
    Task<IReadOnlyList<string>> GetAllApptIdsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<Appointment>> GetProviderDayAsync(string npi, DateOnly date, CancellationToken ct = default);
    Task<IReadOnlyList<Appointment>> GetScheduleAsync(DateOnly date, CancellationToken ct = default);
    Task AddAsync(Appointment appointment, CancellationToken ct = default);
}

public interface IBillingRepository
{
    Task<IReadOnlyList<string>> GetAllBillIdsAsync(CancellationToken ct = default);
    Task<bool> ExistsPostedAsync(string mrn, string apptId, string serviceCode, CancellationToken ct = default);
    Task<IReadOnlyList<BillingCharge>> GetOpenForPatientAsync(string mrn, CancellationToken ct = default);
    Task<IReadOnlyList<BillingCharge>> GetAllOpenAsync(CancellationToken ct = default);
    Task<IReadOnlyList<BillingCharge>> GetForPatientAsync(string mrn, CancellationToken ct = default);
    Task AddAsync(BillingCharge charge, CancellationToken ct = default);
}
