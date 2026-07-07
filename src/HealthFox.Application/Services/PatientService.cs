using HealthFox.Application.Abstractions;
using HealthFox.Application.Dtos;
using HealthFox.Domain.Entities;
using HealthFox.Domain.Enums;
using HealthFox.Domain.Rules;

namespace HealthFox.Application.Services;

/// <summary>
/// Patient domain use-cases. Replaces the procedural PATIENT.PRG. Business
/// rules are delegated to the pure <c>Domain.Rules</c> classes (BR-01..BR-05).
/// </summary>
public class PatientService
{
    private readonly IPatientRepository _patients;
    private readonly IPayerRepository _payers;
    private readonly IUnitOfWork _uow;

    public PatientService(IPatientRepository patients, IPayerRepository payers, IUnitOfWork uow)
    {
        _patients = patients;
        _payers = payers;
        _uow = uow;
    }

    public async Task<IReadOnlyList<PatientDto>> GetAllAsync(CancellationToken ct = default)
    {
        var patients = await _patients.GetAllAsync(ct);
        return patients.Select(Map).ToList();
    }

    public async Task<PatientDto?> GetByMrnAsync(string mrn, CancellationToken ct = default)
    {
        var patient = await _patients.GetByMrnAsync(mrn, ct);
        return patient is null ? null : Map(patient);
    }

    /// <summary>
    /// BR-01/BR-04/BR-05 — validate, assign a new MRN, and persist a new patient
    /// (balance 0, active, created stamped once).
    /// </summary>
    public async Task<Result<PatientDto>> CreateAsync(CreatePatientRequest req, CancellationToken ct = default)
    {
        var validation = PatientValidator.Validate(
            req.LastName, req.FirstName, req.DateOfBirth, req.Sex, req.Province, req.PostalCode);
        if (!validation.IsValid)
            return Result<PatientDto>.Fail(validation.Error!);

        // BR-04(f) payer must exist — owned by the application layer.
        if (!await _payers.ExistsAsync(req.PayerCode, ct))
            return Result<PatientDto>.Fail("Unknown payer / coverage code.");

        var mrns = await _patients.GetAllMrnsAsync(ct);
        var patient = new Patient
        {
            Mrn = IdGenerator.NextMrn(mrns),
            LastName = req.LastName.Trim(),
            FirstName = req.FirstName.Trim(),
            DateOfBirth = req.DateOfBirth,
            Sex = StatusCodes.SexFromLegacy(req.Sex),
            Phone = req.Phone?.Trim() ?? string.Empty,
            Address1 = req.Address1?.Trim() ?? string.Empty,
            City = req.City?.Trim() ?? string.Empty,
            Province = req.Province.Trim().ToUpperInvariant(),
            PostalCode = req.PostalCode.Trim().ToUpperInvariant(),
            PayerCode = req.PayerCode.Trim().ToUpperInvariant(),
            Balance = 0m,             // BR-05
            Active = true,            // BR-05
            Created = DateOnly.FromDateTime(DateTime.Today)
        };
        await _patients.AddAsync(patient, ct);
        await _uow.SaveChangesAsync(ct);
        return Result<PatientDto>.Ok(Map(patient));
    }

    internal static PatientDto Map(Patient p) => new(
        p.Mrn, p.LastName, p.FirstName, p.DateOfBirth,
        AgeCalculator.AgeInYears(p.DateOfBirth), StatusCodes.ToLegacy(p.Sex),
        p.Phone, p.Address1, p.City, p.Province, p.PostalCode, p.PayerCode,
        p.Balance, p.Active);
}
