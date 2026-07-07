using HealthFox.Application.Dtos;
using HealthFox.Domain.Enums;

namespace HealthFox.Tests.Services;

public class BillingServiceTests
{
    [Fact]
    public async Task Preview_matches_calculator()
    {
        using var t = new TestDb();
        var result = await t.Billing.PreviewAsync("P0000003", "PHYSIO"); // SUNL 80%, taxable
        Assert.True(result.Success);
        Assert.Equal(21.47m, result.Value!.PatientResponsibility);
    }

    [Fact]
    public async Task Post_adds_charge_and_increases_balance()
    {
        using var t = new TestDb();
        // P0000005 = SELF payer, XRAY taxable -> 140 + 13% = 158.20
        var result = await t.Billing.PostAsync(new PostChargeRequest("P0000005", "", "XRAY"));

        Assert.True(result.Success);
        Assert.Equal(158.20m, result.Value!.PatientResponsibility);
        var patient = await t.Patients.GetByMrnAsync("P0000005");
        Assert.Equal(158.20m, patient!.Balance);
    }

    [Fact]
    public async Task Duplicate_post_is_blocked()
    {
        using var t = new TestDb();
        var first = await t.Billing.PostAsync(new PostChargeRequest("P0000005", "A000000099", "XRAY"));
        var second = await t.Billing.PostAsync(new PostChargeRequest("P0000005", "A000000099", "XRAY"));

        Assert.True(first.Success);
        Assert.False(second.Success);
        Assert.Contains("already posted", second.Error);
    }

    [Fact]
    public async Task Payment_applies_fifo_and_marks_charge_paid()
    {
        using var t = new TestDb();
        // Seeded: P0000003 owes 21.47 (one open PHYSIO charge).
        var pay = await t.Billing.ApplyPaymentAsync(new ApplyPaymentRequest("P0000003", 21.47m));

        Assert.True(pay.Success);
        Assert.Equal(21.47m, pay.Value);

        var patient = await t.Patients.GetByMrnAsync("P0000003");
        Assert.Equal(0m, patient!.Balance);

        var charges = await t.Billing.GetForPatientAsync("P0000003");
        Assert.All(charges, c => Assert.Equal(ChargeStatus.Paid, c.Status));
    }

    [Fact]
    public async Task Payment_must_be_positive()
    {
        using var t = new TestDb();
        var pay = await t.Billing.ApplyPaymentAsync(new ApplyPaymentRequest("P0000003", 0m));
        Assert.False(pay.Success);
    }
}
