using HealthFox.Domain.Entities;

namespace HealthFox.Domain.Rules;

/// <summary>Full charge breakdown produced by <see cref="ChargeCalculator"/>.</summary>
public readonly record struct ChargeBreakdown(
    decimal BaseFee,
    decimal SeniorDiscount,
    decimal DiscountedFee,
    decimal InsuranceAdjustment,
    decimal InsurancePaid,
    decimal Tax,
    decimal PatientResponsibility);

/// <summary>
/// BR-06..BR-10 — charge calculation. Faithful, order-preserving port of
/// legacy BILLING.PRG &gt; CalcCharge. The order of operations matters:
/// discount → insurance → tax → patient responsibility.
/// </summary>
public static class ChargeCalculator
{
    public const decimal TaxRate = 0.13m;      // BR-08 Ontario HST 13%
    public const decimal SeniorDiscountRate = 0.10m; // BR-07 senior discount 10%

    private const string CosmeticSpecialty = "COSMETIC";

    public static ChargeBreakdown Calculate(Patient patient, Payer payer, ServiceCode service)
    {
        ArgumentNullException.ThrowIfNull(patient);
        ArgumentNullException.ThrowIfNull(payer);
        ArgumentNullException.ThrowIfNull(service);

        var baseFee = service.BaseFee;                                    // BR-06

        // BR-07 senior discount on the base fee.
        var discount = AgeCalculator.IsSenior(patient.DateOfBirth)
            ? decimal.Round(baseFee * SeniorDiscountRate, 2)
            : 0m;
        var discountedFee = baseFee - discount;

        // BR-09 insurance: provincial plans cover eligible (non-cosmetic)
        // services in full; otherwise the payer covers InsurancePercent%.
        var provincialCovered = payer.IsProvincial &&
            !string.Equals(service.Specialty.Trim(), CosmeticSpecialty,
                StringComparison.OrdinalIgnoreCase);

        var insurancePaid = provincialCovered
            ? discountedFee
            : decimal.Round(discountedFee * (payer.InsurancePercent / 100m), 2);

        // BR-08 tax applies only to the patient-responsible portion of taxable,
        // non-provincially-covered services.
        var tax = (service.Taxable && !provincialCovered)
            ? decimal.Round((discountedFee - insurancePaid) * TaxRate, 2)
            : 0m;

        // BR-10 patient responsibility, floored at 0.
        var patientResponsibility = Math.Max(discountedFee - insurancePaid + tax, 0m);

        return new ChargeBreakdown(
            BaseFee: baseFee,
            SeniorDiscount: discount,
            DiscountedFee: discountedFee,
            InsuranceAdjustment: insurancePaid,
            InsurancePaid: insurancePaid,
            Tax: tax,
            PatientResponsibility: patientResponsibility);
    }
}
