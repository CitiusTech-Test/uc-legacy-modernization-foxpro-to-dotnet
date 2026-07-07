using HealthFox.Application.Dtos;
using HealthFox.Domain.Enums;
using HealthFox.Domain.Rules;

namespace HealthFox.Tests.Services;

public class AppointmentServiceTests
{
    private static readonly DateOnly Soon = DateOnly.FromDateTime(DateTime.Today.AddDays(5));

    [Fact]
    public async Task Book_valid_starts_scheduled()
    {
        using var t = new TestDb();
        // Provider 1000000001 = Family Medicine, OFFICE service matches.
        var result = await t.Appointments.BookAsync(new BookAppointmentRequest(
            "P0000008", "1000000001", Soon, "08:00", 20, "OFFICE"));

        Assert.True(result.Success);
        Assert.Equal(AppointmentStatus.Scheduled, result.Value!.Status);
    }

    [Fact]
    public async Task Book_rejects_specialty_mismatch()
    {
        using var t = new TestDb();
        // Family Medicine provider cannot deliver an XRAY (Radiology).
        var result = await t.Appointments.BookAsync(new BookAppointmentRequest(
            "P0000008", "1000000001", Soon, "08:00", 20, "XRAY"));

        Assert.False(result.Success);
        Assert.Contains("specialty", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Book_rejects_double_booking()
    {
        using var t = new TestDb();
        var first = await t.Appointments.BookAsync(new BookAppointmentRequest(
            "P0000008", "1000000001", Soon, "08:00", 30, "OFFICE"));
        var overlap = await t.Appointments.BookAsync(new BookAppointmentRequest(
            "P0000007", "1000000001", Soon, "08:15", 30, "OFFICE"));

        Assert.True(first.Success);
        Assert.False(overlap.Success);
        Assert.Contains("booked", overlap.Error);
    }

    [Fact]
    public async Task Illegal_status_change_is_rejected()
    {
        using var t = new TestDb();
        var book = await t.Appointments.BookAsync(new BookAppointmentRequest(
            "P0000008", "1000000001", Soon, "08:00", 20, "OFFICE"));

        var jump = await t.Appointments.SetStatusAsync(book.Value!.ApptId, AppointmentStatus.Completed);
        Assert.False(jump.Success);
    }

    [Fact]
    public async Task Completing_visit_autoposts_charge()
    {
        using var t = new TestDb();
        var book = await t.Appointments.BookAsync(new BookAppointmentRequest(
            "P0000005", "1000000001", Soon, "08:00", 20, "OFFICE"));
        var id = book.Value!.ApptId;

        Assert.True((await t.Appointments.SetStatusAsync(id, AppointmentStatus.Confirmed)).Success);
        Assert.True((await t.Appointments.SetStatusAsync(id, AppointmentStatus.InProgress)).Success);
        Assert.True((await t.Appointments.SetStatusAsync(id, AppointmentStatus.Completed)).Success);

        var charges = await t.Billing.GetForPatientAsync("P0000005");
        Assert.Contains(charges, c => c.ApptId == id);
    }

    [Fact]
    public async Task Cancel_within_24h_charges_late_fee()
    {
        using var t = new TestDb();
        var tomorrow = DateOnly.FromDateTime(DateTime.Today.AddDays(1));
        var book = await t.Appointments.BookAsync(new BookAppointmentRequest(
            "P0000008", "1000000001", tomorrow, "07:00", 20, "OFFICE"));

        var cancel = await t.Appointments.CancelAsync(book.Value!.ApptId, CancellationReason.NoShow);
        Assert.True(cancel.Success);
        Assert.Equal(50.00m, cancel.Value);
    }
}
