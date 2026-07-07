using HealthFox.Application.Abstractions;
using HealthFox.Application.Dtos;
using HealthFox.Domain.Entities;
using HealthFox.Domain.Enums;
using HealthFox.Domain.Rules;

namespace HealthFox.Application.Services;

/// <summary>
/// Scheduling use-cases. Replaces the procedural APPOINT.PRG. Workflow, slot
/// and fee rules are delegated to the pure Domain rule classes
/// (BR-15/BR-17/BR-18/BR-20); completing a visit auto-posts its charge (BR-19).
/// </summary>
public class AppointmentService
{
    private readonly IAppointmentRepository _appointments;
    private readonly IPatientRepository _patients;
    private readonly IProviderRepository _providers;
    private readonly IServiceCodeRepository _services;
    private readonly BillingService _billing;
    private readonly IUnitOfWork _uow;

    public AppointmentService(
        IAppointmentRepository appointments, IPatientRepository patients,
        IProviderRepository providers, IServiceCodeRepository services,
        BillingService billing, IUnitOfWork uow)
    {
        _appointments = appointments;
        _patients = patients;
        _providers = providers;
        _services = services;
        _billing = billing;
        _uow = uow;
    }

    public async Task<IReadOnlyList<AppointmentDto>> GetAllAsync(CancellationToken ct = default)
    {
        var appts = await _appointments.GetAllAsync(ct);
        return appts.Select(Map).ToList();
    }

    /// <summary>
    /// BR-18 — book a visit: valid patient, active provider, provider specialty
    /// must match the service specialty, and the slot must be free (BR-17).
    /// </summary>
    public async Task<Result<AppointmentDto>> BookAsync(BookAppointmentRequest req, CancellationToken ct = default)
    {
        var patient = await _patients.GetByMrnAsync(req.PatientMrn, ct);
        if (patient is null)
            return Result<AppointmentDto>.Fail("Unknown patient.");

        var provider = await _providers.GetByNpiAsync(req.ProviderNpi, ct);
        if (provider is null || !provider.Active)
            return Result<AppointmentDto>.Fail("Unknown or inactive provider.");

        var service = await _services.GetByCodeAsync(req.ServiceCode, ct);
        if (service is null)
            return Result<AppointmentDto>.Fail("Unknown service code.");

        if (!string.Equals(provider.Specialty.Trim(), service.Specialty.Trim(), StringComparison.OrdinalIgnoreCase))
            return Result<AppointmentDto>.Fail("Provider specialty does not match the service.");

        var dayAppts = await _appointments.GetProviderDayAsync(req.ProviderNpi, req.Date, ct);
        if (!SlotChecker.IsSlotFree(dayAppts, req.Time, req.DurationMinutes))
            return Result<AppointmentDto>.Fail("Provider is already booked for that time.");

        var ids = await _appointments.GetAllApptIdsAsync(ct);
        var now = DateTime.Now;
        var appt = new Appointment
        {
            ApptId = IdGenerator.NextApptId(ids),
            PatientMrn = patient.Mrn,
            ProviderNpi = provider.Npi,
            Date = req.Date,
            Time = req.Time,
            DurationMinutes = req.DurationMinutes,
            ServiceCode = service.Code,
            Status = AppointmentStatus.Scheduled,   // BR-18 new appts start Scheduled
            Notes = string.Empty,
            Created = now,
            Updated = now
        };
        await _appointments.AddAsync(appt, ct);
        await _uow.SaveChangesAsync(ct);
        appt.Patient = patient;
        appt.Provider = provider;
        return Result<AppointmentDto>.Ok(Map(appt));
    }

    /// <summary>
    /// BR-15/BR-19 — change status honoring the workflow; completing a visit
    /// auto-posts the service charge.
    /// </summary>
    public async Task<Result<AppointmentDto>> SetStatusAsync(string apptId, AppointmentStatus target, CancellationToken ct = default)
    {
        var appt = await _appointments.GetByApptIdAsync(apptId, ct);
        if (appt is null)
            return Result<AppointmentDto>.Fail("Appointment not found.");

        if (!AppointmentWorkflow.CanTransition(appt.Status, target))
            return Result<AppointmentDto>.Fail(
                $"Illegal status change {appt.Status} -> {target}.");

        appt.Status = target;
        appt.Updated = DateTime.Now;

        if (target == AppointmentStatus.Completed)   // BR-19 auto-post
        {
            var post = await _billing.PostAsync(
                new PostChargeRequest(appt.PatientMrn, appt.ApptId, appt.ServiceCode), ct);
            // PostAsync already persisted; ignore duplicate-post message on replays.
        }
        else
        {
            await _uow.SaveChangesAsync(ct);
        }
        return Result<AppointmentDto>.Ok(Map(appt));
    }

    /// <summary>
    /// BR-20 — cancel a visit, computing any late-cancel / no-show fee.
    /// Returns the fee assessed (0 when none).
    /// </summary>
    public async Task<Result<decimal>> CancelAsync(string apptId, CancellationReason reason, CancellationToken ct = default)
    {
        var appt = await _appointments.GetByApptIdAsync(apptId, ct);
        if (appt is null)
            return Result<decimal>.Fail("Appointment not found.");

        var target = reason == CancellationReason.NoShow
            ? AppointmentStatus.NoShow
            : AppointmentStatus.Cancelled;
        if (!AppointmentWorkflow.CanTransition(appt.Status, target))
            return Result<decimal>.Fail($"Illegal status change {appt.Status} -> {target}.");

        var fee = CancellationFeeCalculator.Fee(appt, reason);
        appt.Status = target;
        appt.Updated = DateTime.Now;
        await _uow.SaveChangesAsync(ct);
        return Result<decimal>.Ok(fee);
    }

    internal static AppointmentDto Map(Appointment a) => new(
        a.ApptId, a.PatientMrn, a.Patient?.FullName ?? string.Empty,
        a.ProviderNpi, a.Provider is null ? string.Empty : $"Dr. {a.Provider.LastName}",
        a.Date, a.Time, a.DurationMinutes, a.ServiceCode, a.Status);
}
