namespace HealthFox.Domain.Enums;

/// <summary>
/// Maps the single-character legacy status codes to/from the modern enums.
/// Keeping the mapping in one place makes the DBF migration lossless and gives
/// the .NET code a single source of truth for the legacy on-disk representation.
/// </summary>
public static class StatusCodes
{
    public static AppointmentStatus AppointmentFromLegacy(string code) => code?.Trim().ToUpperInvariant() switch
    {
        "S" => AppointmentStatus.Scheduled,
        "C" => AppointmentStatus.Confirmed,
        "I" => AppointmentStatus.InProgress,
        "D" => AppointmentStatus.Completed,
        "X" => AppointmentStatus.Cancelled,
        "N" => AppointmentStatus.NoShow,
        _ => throw new ArgumentException($"Unknown appointment status code '{code}'.")
    };

    public static string ToLegacy(AppointmentStatus status) => status switch
    {
        AppointmentStatus.Scheduled => "S",
        AppointmentStatus.Confirmed => "C",
        AppointmentStatus.InProgress => "I",
        AppointmentStatus.Completed => "D",
        AppointmentStatus.Cancelled => "X",
        AppointmentStatus.NoShow => "N",
        _ => throw new ArgumentOutOfRangeException(nameof(status))
    };

    public static Sex SexFromLegacy(string code) => code?.Trim().ToUpperInvariant() switch
    {
        "M" => Sex.Male,
        "F" => Sex.Female,
        "X" => Sex.Other,
        _ => throw new ArgumentException($"Unknown sex code '{code}'.")
    };

    public static string ToLegacy(Sex sex) => sex switch
    {
        Sex.Male => "M",
        Sex.Female => "F",
        Sex.Other => "X",
        _ => throw new ArgumentOutOfRangeException(nameof(sex))
    };

    public static ChargeStatus ChargeFromLegacy(string code) => code?.Trim().ToUpperInvariant() switch
    {
        "O" => ChargeStatus.Open,
        "P" => ChargeStatus.Paid,
        _ => throw new ArgumentException($"Unknown charge status code '{code}'.")
    };
}
