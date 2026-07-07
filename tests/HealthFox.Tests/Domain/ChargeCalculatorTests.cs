using HealthFox.Domain.Entities;
using HealthFox.Domain.Enums;
using HealthFox.Domain.Rules;

namespace HealthFox.Tests.Domain;

/// <summary>
/// BR-06..BR-10 charge calculation. Mirrors the side-by-side worked examples in
/// docs/FUNCTIONAL_COMPARISON.md so the .NET output matches the legacy
/// BILLING.PRG numbers exactly.
/// </summary>
public class ChargeCalculatorTests
{
    private static Patient PatientAged(int age, string payerCode = "SELF")
        => new()
        {
            Mrn = "P0000001",
            DateOfBirth = DateOnly.FromDateTime(DateTime.Today).AddYears(-age),
            PayerCode = payerCode
        };

    private static Payer Payer(string code, decimal pct, bool provincial)
        => new() { Code = code, Name = code, InsurancePercent = pct, IsProvincial = provincial };

    private static ServiceCode Service(string code, decimal fee, bool taxable, string specialty)
        => new() { Code = code, Description = code, BaseFee = fee, Taxable = taxable, Specialty = specialty };

    [Fact]
    public void Senior_on_provincial_plan_pays_nothing()
    {
        // P0000006-style: age 71, OHIP (provincial 100%), OFFICE $85 non-taxable.
        var b = ChargeCalculator.Calculate(
            PatientAged(71, "OHIP"),
            Payer("OHIP", 100, provincial: true),
            Service("OFFICE", 85m, taxable: false, "Family Medicine"));

        Assert.Equal(85m, b.BaseFee);
        Assert.Equal(8.50m, b.SeniorDiscount);   // BR-07 10% of 85
        Assert.Equal(76.50m, b.DiscountedFee);
        Assert.Equal(76.50m, b.InsurancePaid);   // BR-09 provincial covers full
        Assert.Equal(0m, b.Tax);                 // BR-08 no patient portion
        Assert.Equal(0m, b.PatientResponsibility);
    }

    [Fact]
    public void Nonsenior_private_taxable_service_computes_tax_on_patient_portion()
    {
        // P0000003-style: age 35, SUNL (private 80%), PHYSIO $95 taxable.
        var b = ChargeCalculator.Calculate(
            PatientAged(35, "SUNL"),
            Payer("SUNL", 80, provincial: false),
            Service("PHYSIO", 95m, taxable: true, "Physiotherapy"));

        Assert.Equal(0m, b.SeniorDiscount);
        Assert.Equal(95m, b.DiscountedFee);
        Assert.Equal(76.00m, b.InsurancePaid);   // 80% of 95
        Assert.Equal(2.47m, b.Tax);              // 13% of (95 - 76)
        Assert.Equal(21.47m, b.PatientResponsibility);
    }

    [Fact]
    public void Self_pay_bears_full_discounted_fee_plus_tax()
    {
        var b = ChargeCalculator.Calculate(
            PatientAged(40, "SELF"),
            Payer("SELF", 0, provincial: false),
            Service("XRAY", 140m, taxable: true, "Radiology"));

        Assert.Equal(0m, b.InsurancePaid);
        Assert.Equal(18.20m, b.Tax);             // 13% of 140
        Assert.Equal(158.20m, b.PatientResponsibility);
    }

    [Fact]
    public void Cosmetic_service_falls_out_of_provincial_full_coverage()
    {
        // BR-09 carve-out: cosmetic work takes the payer-percentage path
        // instead of provincial full coverage, so tax now applies to the
        // patient-responsible portion. (With a 100%-provincial payer the
        // percentage path still lands the patient at $0 — the carve-out only
        // bites when the provincial plan covers < 100%.)
        var provincial80 = Payer("PROV80", 80, provincial: true);
        var cosmetic = ChargeCalculator.Calculate(
            PatientAged(50, "PROV80"), provincial80,
            Service("DERMA", 300m, taxable: true, "Cosmetic"));
        var nonCosmetic = ChargeCalculator.Calculate(
            PatientAged(50, "PROV80"), provincial80,
            Service("XRAY", 300m, taxable: true, "Radiology"));

        // Non-cosmetic on a provincial plan is fully covered and tax-exempt.
        Assert.Equal(300m, nonCosmetic.InsurancePaid);
        Assert.Equal(0m, nonCosmetic.PatientResponsibility);

        // Cosmetic drops to 80% coverage + tax on the remainder.
        Assert.Equal(240.00m, cosmetic.InsurancePaid);   // 80% of 300
        Assert.Equal(7.80m, cosmetic.Tax);               // 13% of 60
        Assert.Equal(67.80m, cosmetic.PatientResponsibility);
    }

    [Fact]
    public void Senior_discount_applies_before_insurance_split()
    {
        // Order-of-operations guard: 10% off 220 = 198, then 70% insured.
        var b = ChargeCalculator.Calculate(
            PatientAged(70, "MANU"),
            Payer("MANU", 70, provincial: false),
            Service("CONSUL", 220m, taxable: false, "Cardiology"));

        Assert.Equal(22.00m, b.SeniorDiscount);
        Assert.Equal(198.00m, b.DiscountedFee);
        Assert.Equal(138.60m, b.InsurancePaid);  // 70% of 198
        Assert.Equal(0m, b.Tax);                 // non-taxable
        Assert.Equal(59.40m, b.PatientResponsibility);
    }
}
