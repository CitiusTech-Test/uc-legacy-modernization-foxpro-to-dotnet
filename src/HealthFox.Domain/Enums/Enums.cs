namespace HealthFox.Domain.Enums;

/// <summary>Biological sex code. Legacy PATIENT.SEX C(1) in {M,F,X}.</summary>
public enum Sex
{
    Male,
    Female,
    Other
}

/// <summary>
/// Appointment lifecycle. Legacy APPOINT.STATUS C(1):
/// S=Scheduled, C=Confirmed, I=InProgress, D=Completed, X=Cancelled, N=NoShow.
/// </summary>
public enum AppointmentStatus
{
    Scheduled,
    Confirmed,
    InProgress,
    Completed,
    Cancelled,
    NoShow
}

/// <summary>Billing charge state. Legacy BILLING.STATUS C(1): O=Open, P=Paid.</summary>
public enum ChargeStatus
{
    Open,
    Paid
}
