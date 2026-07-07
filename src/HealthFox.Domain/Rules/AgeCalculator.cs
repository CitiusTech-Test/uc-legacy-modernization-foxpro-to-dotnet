namespace HealthFox.Domain.Rules;

/// <summary>
/// BR-02 / BR-03 — age and senior status.
/// Faithful port of legacy PATIENT.PRG &gt; CalcAge / IsSenior.
/// </summary>
public static class AgeCalculator
{
    public const int SeniorAge = 65;

    /// <summary>BR-02 completed years as of a reference date (default = today).</summary>
    public static int AgeInYears(DateOnly dateOfBirth, DateOnly? asOf = null)
    {
        var reference = asOf ?? DateOnly.FromDateTime(DateTime.Today);
        var age = reference.Year - dateOfBirth.Year;
        if (reference.Month < dateOfBirth.Month ||
            (reference.Month == dateOfBirth.Month && reference.Day < dateOfBirth.Day))
        {
            age--;
        }
        return age;
    }

    /// <summary>BR-03 senior = age &gt;= 65 (drives the billing discount).</summary>
    public static bool IsSenior(DateOnly dateOfBirth, DateOnly? asOf = null)
        => AgeInYears(dateOfBirth, asOf) >= SeniorAge;
}
