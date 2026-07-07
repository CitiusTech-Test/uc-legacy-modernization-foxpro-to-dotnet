using HealthFox.Domain.Entities;
using HealthFox.Domain.Enums;

namespace HealthFox.Domain.Rules;

/// <summary>
/// BR-15 — appointment status workflow. Faithful port of APPOINT.PRG &gt;
/// CanTransition. Terminal states (Completed, Cancelled, NoShow) allow no
/// further transitions.
/// </summary>
public static class AppointmentWorkflow
{
    private static readonly Dictionary<AppointmentStatus, AppointmentStatus[]> Allowed = new()
    {
        [AppointmentStatus.Scheduled] = new[]
        {
            AppointmentStatus.Confirmed, AppointmentStatus.Cancelled, AppointmentStatus.NoShow
        },
        [AppointmentStatus.Confirmed] = new[]
        {
            AppointmentStatus.InProgress, AppointmentStatus.Cancelled, AppointmentStatus.NoShow
        },
        [AppointmentStatus.InProgress] = new[]
        {
            AppointmentStatus.Completed
        },
    };

    public static bool CanTransition(AppointmentStatus from, AppointmentStatus to)
        => Allowed.TryGetValue(from, out var next) && Array.IndexOf(next, to) >= 0;
}

/// <summary>BR-17 — provider double-booking / slot overlap detection.</summary>
public static class SlotChecker
{
    private static int MinutesOfDay(string hhmm)
    {
        var parts = hhmm.Split(':');
        return int.Parse(parts[0]) * 60 + int.Parse(parts[1]);
    }

    /// <summary>
    /// True when [start, start+duration) does NOT overlap any existing
    /// non-cancelled / non-no-show appointment for the same provider on the
    /// same day (excluding the appointment being edited, if any).
    /// </summary>
    public static bool IsSlotFree(
        IEnumerable<Appointment> providerDayAppointments,
        string time, int durationMinutes, string? exceptApptId = null)
    {
        var start = MinutesOfDay(time);
        var end = start + durationMinutes;

        foreach (var appt in providerDayAppointments)
        {
            if (appt.Status is AppointmentStatus.Cancelled or AppointmentStatus.NoShow)
                continue;
            if (exceptApptId is not null && appt.ApptId == exceptApptId)
                continue;

            var otherStart = MinutesOfDay(appt.Time);
            var otherEnd = otherStart + appt.DurationMinutes;
            if (start < otherEnd && otherStart < end)
                return false; // overlap
        }
        return true;
    }
}

/// <summary>Reason a cancellation fee is being assessed.</summary>
public enum CancellationReason
{
    Cancel,
    NoShow
}

/// <summary>
/// BR-20 — cancellation / no-show fees. Faithful port of APPOINT.PRG &gt;
/// CancelFee: no-show = $50; cancel within 24h of start = $25; otherwise $0.
/// </summary>
public static class CancellationFeeCalculator
{
    public const decimal NoShowFee = 50.00m;
    public const decimal LateCancelFee = 25.00m;
    public const int LateCancelWindowHours = 24;

    private static int MinutesOfDay(string hhmm)
    {
        var parts = hhmm.Split(':');
        return int.Parse(parts[0]) * 60 + int.Parse(parts[1]);
    }

    public static decimal Fee(Appointment appointment, CancellationReason reason, DateTime? now = null)
    {
        var reference = now ?? DateTime.Now;
        if (reason == CancellationReason.NoShow)
            return NoShowFee;

        var start = appointment.Date.ToDateTime(TimeOnly.MinValue)
            .AddMinutes(MinutesOfDay(appointment.Time));
        var hoursUntil = (start - reference).TotalHours;
        return hoursUntil < LateCancelWindowHours ? LateCancelFee : 0m;
    }
}
