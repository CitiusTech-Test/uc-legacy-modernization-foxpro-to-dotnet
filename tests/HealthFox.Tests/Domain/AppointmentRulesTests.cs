using HealthFox.Domain.Entities;
using HealthFox.Domain.Enums;
using HealthFox.Domain.Rules;

namespace HealthFox.Tests.Domain;

public class AppointmentWorkflowTests
{
    [Theory]
    [InlineData(AppointmentStatus.Scheduled, AppointmentStatus.Confirmed)]
    [InlineData(AppointmentStatus.Scheduled, AppointmentStatus.Cancelled)]
    [InlineData(AppointmentStatus.Scheduled, AppointmentStatus.NoShow)]
    [InlineData(AppointmentStatus.Confirmed, AppointmentStatus.InProgress)]
    [InlineData(AppointmentStatus.InProgress, AppointmentStatus.Completed)]
    public void Allows_legal_transitions(AppointmentStatus from, AppointmentStatus to)
        => Assert.True(AppointmentWorkflow.CanTransition(from, to));

    [Theory]
    [InlineData(AppointmentStatus.Scheduled, AppointmentStatus.Completed)]   // must be seen first
    [InlineData(AppointmentStatus.Confirmed, AppointmentStatus.Completed)]   // must go InProgress
    [InlineData(AppointmentStatus.Completed, AppointmentStatus.Cancelled)]   // terminal
    [InlineData(AppointmentStatus.Cancelled, AppointmentStatus.Scheduled)]   // terminal
    [InlineData(AppointmentStatus.NoShow, AppointmentStatus.Confirmed)]      // terminal
    public void Rejects_illegal_transitions(AppointmentStatus from, AppointmentStatus to)
        => Assert.False(AppointmentWorkflow.CanTransition(from, to));
}

public class SlotCheckerTests
{
    private static Appointment At(string time, int duration, AppointmentStatus status = AppointmentStatus.Scheduled)
        => new() { ApptId = "A" + time, Time = time, DurationMinutes = duration, Status = status };

    [Fact]
    public void Free_when_no_overlap()
    {
        var existing = new[] { At("09:00", 30) };
        Assert.True(SlotChecker.IsSlotFree(existing, "09:30", 30));
    }

    [Fact]
    public void Blocked_when_overlapping()
    {
        var existing = new[] { At("09:00", 30) };
        Assert.False(SlotChecker.IsSlotFree(existing, "09:15", 30));
    }

    [Fact]
    public void Cancelled_and_noshow_slots_do_not_block()
    {
        var existing = new[]
        {
            At("09:00", 30, AppointmentStatus.Cancelled),
            At("09:00", 30, AppointmentStatus.NoShow)
        };
        Assert.True(SlotChecker.IsSlotFree(existing, "09:00", 30));
    }

    [Fact]
    public void Editing_same_appointment_is_ignored()
    {
        var existing = new[] { At("09:00", 30) };
        Assert.True(SlotChecker.IsSlotFree(existing, "09:00", 30, exceptApptId: "A09:00"));
    }
}

public class CancellationFeeTests
{
    private static Appointment Appt(DateOnly date, string time)
        => new() { ApptId = "A1", Date = date, Time = time };

    [Fact]
    public void NoShow_is_fifty()
    {
        var appt = Appt(DateOnly.FromDateTime(DateTime.Today), "09:00");
        Assert.Equal(50.00m, CancellationFeeCalculator.Fee(appt, CancellationReason.NoShow));
    }

    [Fact]
    public void Late_cancel_within_24h_is_twentyfive()
    {
        var now = new DateTime(2026, 1, 10, 8, 0, 0);
        var appt = Appt(new DateOnly(2026, 1, 10), "18:00"); // 10h away
        Assert.Equal(25.00m, CancellationFeeCalculator.Fee(appt, CancellationReason.Cancel, now));
    }

    [Fact]
    public void Early_cancel_is_free()
    {
        var now = new DateTime(2026, 1, 10, 8, 0, 0);
        var appt = Appt(new DateOnly(2026, 1, 15), "09:00"); // days away
        Assert.Equal(0m, CancellationFeeCalculator.Fee(appt, CancellationReason.Cancel, now));
    }
}
