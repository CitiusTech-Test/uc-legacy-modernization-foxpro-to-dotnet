using HealthFox.Application.Abstractions;
using HealthFox.Application.Dtos;
using HealthFox.Domain.Entities;
using HealthFox.Domain.Enums;
using HealthFox.Domain.Rules;

namespace HealthFox.Application.Services;

/// <summary>
/// Charge calculation, posting, and payments. Replaces the procedural
/// BILLING.PRG. Calculation logic lives in <see cref="ChargeCalculator"/>
/// (BR-06..BR-10); this service orchestrates persistence and the A/R balance
/// side effects (BR-12/BR-13).
/// </summary>
public class BillingService
{
    private readonly IBillingRepository _billing;
    private readonly IPatientRepository _patients;
    private readonly IServiceCodeRepository _services;
    private readonly IPayerRepository _payers;
    private readonly IUnitOfWork _uow;

    public BillingService(
        IBillingRepository billing, IPatientRepository patients,
        IServiceCodeRepository services, IPayerRepository payers, IUnitOfWork uow)
    {
        _billing = billing;
        _patients = patients;
        _services = services;
        _payers = payers;
        _uow = uow;
    }

    /// <summary>BR-06..BR-10 — preview a charge without persisting anything.</summary>
    public async Task<Result<ChargePreviewDto>> PreviewAsync(string mrn, string serviceCode, CancellationToken ct = default)
    {
        var patient = await _patients.GetByMrnAsync(mrn, ct);
        if (patient is null)
            return Result<ChargePreviewDto>.Fail("Unknown patient.");
        var service = await _services.GetByCodeAsync(serviceCode, ct);
        if (service is null)
            return Result<ChargePreviewDto>.Fail("Unknown service code.");
        var payer = await _payers.GetByCodeAsync(patient.PayerCode, ct);
        if (payer is null)
            return Result<ChargePreviewDto>.Fail("Patient has no valid payer.");

        var b = ChargeCalculator.Calculate(patient, payer, service);
        return Result<ChargePreviewDto>.Ok(new ChargePreviewDto(
            b.BaseFee, b.SeniorDiscount, b.DiscountedFee, b.InsurancePaid, b.Tax, b.PatientResponsibility));
    }

    /// <summary>
    /// BR-11/BR-12 — post a charge and add the patient-responsible amount to the
    /// running balance. Double-posting the same visit+service is blocked.
    /// </summary>
    public async Task<Result<BillingChargeDto>> PostAsync(PostChargeRequest req, CancellationToken ct = default)
    {
        var patient = await _patients.GetByMrnAsync(req.PatientMrn, ct);
        if (patient is null)
            return Result<BillingChargeDto>.Fail("Unknown patient.");
        var service = await _services.GetByCodeAsync(req.ServiceCode, ct);
        if (service is null)
            return Result<BillingChargeDto>.Fail("Unknown service code.");
        var payer = await _payers.GetByCodeAsync(patient.PayerCode, ct);
        if (payer is null)
            return Result<BillingChargeDto>.Fail("Patient has no valid payer.");

        if (await _billing.ExistsPostedAsync(req.PatientMrn, req.ApptId ?? string.Empty, req.ServiceCode, ct))
            return Result<BillingChargeDto>.Fail("Charge already posted for this visit/service.");

        var b = ChargeCalculator.Calculate(patient, payer, service);
        var billIds = await _billing.GetAllBillIdsAsync(ct);
        var charge = new BillingCharge
        {
            BillId = IdGenerator.NextBillId(billIds),
            PatientMrn = patient.Mrn,
            ApptId = req.ApptId ?? string.Empty,
            ServiceCode = service.Code,
            BillDate = DateOnly.FromDateTime(DateTime.Today),
            BaseFee = b.BaseFee,
            InsuranceAdjustment = b.InsuranceAdjustment,
            InsurancePaid = b.InsurancePaid,
            Tax = b.Tax,
            PatientResponsibility = b.PatientResponsibility,
            Status = ChargeStatus.Open,
            Posted = true
        };
        await _billing.AddAsync(charge, ct);

        patient.Balance += b.PatientResponsibility;   // BR-12 denormalized A/R
        await _uow.SaveChangesAsync(ct);
        return Result<BillingChargeDto>.Ok(Map(charge));
    }

    /// <summary>
    /// BR-13 — apply a payment FIFO against the oldest open charges and reduce
    /// the running balance. Returns the amount actually applied.
    /// </summary>
    public async Task<Result<decimal>> ApplyPaymentAsync(ApplyPaymentRequest req, CancellationToken ct = default)
    {
        var patient = await _patients.GetByMrnAsync(req.PatientMrn, ct);
        if (patient is null)
            return Result<decimal>.Fail("Unknown patient.");
        if (req.Amount <= 0)
            return Result<decimal>.Fail("Payment amount must be positive.");

        var remaining = req.Amount;
        var open = await _billing.GetOpenForPatientAsync(req.PatientMrn, ct);
        foreach (var charge in open.OrderBy(c => c.BillId))
        {
            if (remaining <= 0) break;
            if (charge.PatientResponsibility <= remaining)
            {
                remaining -= charge.PatientResponsibility;
                charge.Status = ChargeStatus.Paid;
            }
            else
            {
                charge.PatientResponsibility -= remaining;
                remaining = 0;
            }
        }

        var applied = req.Amount - remaining;
        patient.Balance = Math.Max(patient.Balance - req.Amount, 0m);
        await _uow.SaveChangesAsync(ct);
        return Result<decimal>.Ok(applied);
    }

    public async Task<IReadOnlyList<BillingChargeDto>> GetForPatientAsync(string mrn, CancellationToken ct = default)
    {
        var charges = await _billing.GetForPatientAsync(mrn, ct);
        return charges.Select(Map).ToList();
    }

    internal static BillingChargeDto Map(BillingCharge c) => new(
        c.BillId, c.PatientMrn, c.ApptId, c.ServiceCode, c.BillDate,
        c.BaseFee, c.InsurancePaid, c.Tax, c.PatientResponsibility, c.Status,
        AgingCalculator.Bucket(c.BillDate));
}
