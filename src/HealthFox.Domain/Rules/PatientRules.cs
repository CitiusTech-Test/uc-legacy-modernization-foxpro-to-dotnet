using System.Text.RegularExpressions;

namespace HealthFox.Domain.Rules;

/// <summary>Result of a validation attempt.</summary>
public readonly record struct ValidationResult(bool IsValid, string? Error)
{
    public static ValidationResult Ok() => new(true, null);
    public static ValidationResult Fail(string message) => new(false, message);
}

/// <summary>
/// BR-04 — patient validation. Faithful port of PATIENT.PRG &gt; ValidPatient /
/// ValidPostal. Payer existence (rule f) is checked by the application layer,
/// which owns the payer set; everything else is pure and lives here.
/// </summary>
public static partial class PatientValidator
{
    private static readonly HashSet<string> Provinces = new(StringComparer.OrdinalIgnoreCase)
    {
        "AB", "BC", "MB", "NB", "NL", "NS", "NT", "NU", "ON", "PE", "QC", "SK", "YT"
    };

    [GeneratedRegex("^[A-Za-z][0-9][A-Za-z][0-9][A-Za-z][0-9]$")]
    private static partial Regex PostalRegex();

    /// <summary>BR-04(e) Canadian postal code ANA NAN (space optional).</summary>
    public static bool IsValidPostalCode(string? postal)
    {
        if (string.IsNullOrWhiteSpace(postal))
            return false;
        var compact = postal.Replace(" ", "").ToUpperInvariant();
        return PostalRegex().IsMatch(compact);
    }

    public static bool IsValidProvince(string? province)
        => !string.IsNullOrWhiteSpace(province) && Provinces.Contains(province.Trim());

    /// <summary>
    /// BR-04(a-e) demographic validation (payer existence handled separately).
    /// </summary>
    public static ValidationResult Validate(
        string? lastName, string? firstName, DateOnly dateOfBirth,
        string sex, string? province, string? postal)
    {
        if (string.IsNullOrWhiteSpace(lastName) || string.IsNullOrWhiteSpace(firstName))
            return ValidationResult.Fail("Last name and first name are required.");

        var today = DateOnly.FromDateTime(DateTime.Today);
        if (dateOfBirth > today)
            return ValidationResult.Fail("Date of birth cannot be in the future.");
        if (AgeCalculator.AgeInYears(dateOfBirth) > 130)
            return ValidationResult.Fail("Date of birth is implausible (age > 130).");

        if (sex is not ("M" or "F" or "X"))
            return ValidationResult.Fail("Sex must be M, F or X.");

        if (!IsValidProvince(province))
            return ValidationResult.Fail("Invalid province code.");

        if (!IsValidPostalCode(postal))
            return ValidationResult.Fail("Postal code must be in A1A 1A1 format.");

        return ValidationResult.Ok();
    }
}

/// <summary>
/// BR-01 / BR-11 / BR-16 — sequential identifier generation. Faithful port of
/// NewMRN / NewBillId / NewApptId: prefix + zero-padded (max existing + 1).
/// IDs are never reused.
/// </summary>
public static class IdGenerator
{
    public static string Next(IEnumerable<string> existingIds, char prefix, int digits)
    {
        var max = 0;
        foreach (var id in existingIds)
        {
            if (string.IsNullOrWhiteSpace(id) || id.Length < 2)
                continue;
            if (int.TryParse(id.AsSpan(1), out var n) && n > max)
                max = n;
        }
        return prefix + (max + 1).ToString().PadLeft(digits, '0');
    }

    public static string NextMrn(IEnumerable<string> existing) => Next(existing, 'P', 7);
    public static string NextBillId(IEnumerable<string> existing) => Next(existing, 'B', 9);
    public static string NextApptId(IEnumerable<string> existing) => Next(existing, 'A', 9);
}

/// <summary>BR-14 — A/R aging bucket for an open charge.</summary>
public static class AgingCalculator
{
    public const string Current = "CURRENT";
    public const string Days30 = "30";
    public const string Days60 = "60";
    public const string Days90Plus = "90+";

    public static string Bucket(DateOnly billDate, DateOnly? asOf = null)
    {
        var reference = asOf ?? DateOnly.FromDateTime(DateTime.Today);
        var days = reference.DayNumber - billDate.DayNumber;
        return days switch
        {
            <= 30 => Current,
            <= 60 => Days30,
            <= 90 => Days60,
            _ => Days90Plus
        };
    }
}
