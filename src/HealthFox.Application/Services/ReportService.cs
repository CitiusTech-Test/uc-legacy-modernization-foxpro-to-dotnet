using HealthFox.Application.Abstractions;
using HealthFox.Application.Dtos;
using HealthFox.Domain.Enums;
using HealthFox.Domain.Rules;

namespace HealthFox.Application.Services;

/// <summary>Reporting use-cases. Replaces REPORTS.PRG (BR-21/BR-22).</summary>
public class ReportService
{
    private readonly IAppointmentRepository _appointments;
    private readonly IProviderRepository _providers;
    private readonly IPatientRepository _patients;
    private readonly IBillingRepository _billing;

    public ReportService(
        IAppointmentRepository appointments, IProviderRepository providers,
        IPatientRepository patients, IBillingRepository billing)
    {
        _appointments = appointments;
        _providers = providers;
        _patients = patients;
        _billing = billing;
    }

    /// <summary>BR-21 — daily schedule ordered by provider then time.</summary>
    public async Task<IReadOnlyList<ScheduleRowDto>> DailyScheduleAsync(DateOnly date, CancellationToken ct = default)
    {
        var appts = await _appointments.GetScheduleAsync(date, ct);
        var providers = (await _providers.GetAllAsync(ct)).ToDictionary(p => p.Npi);
        var patients = (await _patients.GetAllAsync(ct)).ToDictionary(p => p.Mrn);

        return appts
            .Where(a => a.Status != AppointmentStatus.Cancelled)
            .Select(a => new
            {
                Appt = a,
                Provider = providers.GetValueOrDefault(a.ProviderNpi),
                Patient = patients.GetValueOrDefault(a.PatientMrn)
            })
            .OrderBy(x => x.Provider?.LastName)
            .ThenBy(x => x.Appt.Time)
            .Select(x => new ScheduleRowDto(
                x.Appt.Time,
                x.Provider is null ? string.Empty : $"Dr. {x.Provider.LastName}",
                x.Patient?.FullName ?? string.Empty,
                x.Appt.ServiceCode,
                x.Appt.Status))
            .ToList();
    }

    /// <summary>BR-22 — A/R aging: total open patient responsibility per bucket.</summary>
    public async Task<IReadOnlyList<AgingRowDto>> AgingAsync(DateOnly? asOf = null, CancellationToken ct = default)
    {
        var reference = asOf ?? DateOnly.FromDateTime(DateTime.Today);
        var open = await _billing.GetAllOpenAsync(ct);

        var totals = new Dictionary<string, decimal>
        {
            [AgingCalculator.Current] = 0m,
            [AgingCalculator.Days30] = 0m,
            [AgingCalculator.Days60] = 0m,
            [AgingCalculator.Days90Plus] = 0m
        };
        foreach (var charge in open)
        {
            var bucket = AgingCalculator.Bucket(charge.BillDate, reference);
            totals[bucket] += charge.PatientResponsibility;
        }
        return totals.Select(kv => new AgingRowDto(kv.Key, kv.Value)).ToList();
    }
}
