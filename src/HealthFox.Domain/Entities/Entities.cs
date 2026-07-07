using HealthFox.Domain.Enums;

namespace HealthFox.Domain.Entities;

/// <summary>Payer / coverage plan. Replaces legacy PAYTYPE.DBF.</summary>
public class Payer
{
    public int Id { get; set; }
    /// <summary>Legacy PAYTYPE.PAYCODE (natural key, e.g. "OHIP").</summary>
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    /// <summary>Percentage (0-100) of the allowed amount the payer covers.</summary>
    public decimal InsurancePercent { get; set; }
    /// <summary>Provincial health plan (e.g. OHIP/RAMQ) — covers eligible services 100%.</summary>
    public bool IsProvincial { get; set; }
}

/// <summary>Billable service / fee schedule item. Replaces legacy SVCCODE.DBF.</summary>
public class ServiceCode
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal BaseFee { get; set; }
    public bool Taxable { get; set; }
    /// <summary>Specialty required to deliver this service (matched against provider).</summary>
    public string Specialty { get; set; } = string.Empty;
}

/// <summary>Treating / referring clinician. Replaces legacy PROVIDER.DBF.</summary>
public class Provider
{
    public int Id { get; set; }
    public string Npi { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string Specialty { get; set; } = string.Empty;
    public bool Active { get; set; }
    public DateOnly HireDate { get; set; }

    public string FullName => $"{FirstName} {LastName}".Trim();
}

/// <summary>Patient demographics + running A/R balance. Replaces legacy PATIENT.DBF.</summary>
public class Patient
{
    public int Id { get; set; }
    /// <summary>Medical Record Number, format P + 7 digits (BR-01).</summary>
    public string Mrn { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public DateOnly DateOfBirth { get; set; }
    public Sex Sex { get; set; }
    public string Phone { get; set; } = string.Empty;
    public string Address1 { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string Province { get; set; } = string.Empty;
    public string PostalCode { get; set; } = string.Empty;

    public string PayerCode { get; set; } = string.Empty;
    public Payer? Payer { get; set; }

    /// <summary>Denormalized running balance (mirrors legacy PATIENT.BALANCE).</summary>
    public decimal Balance { get; set; }
    public bool Active { get; set; } = true;
    public DateOnly Created { get; set; }

    public string FullName => $"{FirstName} {LastName}".Trim();
    public ICollection<Appointment> Appointments { get; set; } = new List<Appointment>();
    public ICollection<BillingCharge> Charges { get; set; } = new List<BillingCharge>();
}

/// <summary>Scheduled visit with a status workflow. Replaces legacy APPOINT.DBF.</summary>
public class Appointment
{
    public int Id { get; set; }
    /// <summary>Legacy APPTID, format A + 9 digits (BR-16).</summary>
    public string ApptId { get; set; } = string.Empty;

    public string PatientMrn { get; set; } = string.Empty;
    public Patient? Patient { get; set; }
    public string ProviderNpi { get; set; } = string.Empty;
    public Provider? Provider { get; set; }

    public DateOnly Date { get; set; }
    /// <summary>Start time as "HH:mm" (24h), matching legacy APPTIME.</summary>
    public string Time { get; set; } = "00:00";
    public int DurationMinutes { get; set; }
    public string ServiceCode { get; set; } = string.Empty;
    public AppointmentStatus Status { get; set; } = AppointmentStatus.Scheduled;
    public string Notes { get; set; } = string.Empty;
    public DateTime Created { get; set; }
    public DateTime Updated { get; set; }
}

/// <summary>Posted charge line (one per service). Replaces legacy BILLING.DBF.</summary>
public class BillingCharge
{
    public int Id { get; set; }
    public string BillId { get; set; } = string.Empty;
    public string PatientMrn { get; set; } = string.Empty;
    public Patient? Patient { get; set; }
    public string ApptId { get; set; } = string.Empty;
    public string ServiceCode { get; set; } = string.Empty;
    public DateOnly BillDate { get; set; }

    public decimal BaseFee { get; set; }
    public decimal InsuranceAdjustment { get; set; }
    public decimal InsurancePaid { get; set; }
    public decimal Tax { get; set; }
    /// <summary>Patient responsibility (open balance contribution).</summary>
    public decimal PatientResponsibility { get; set; }

    public ChargeStatus Status { get; set; } = ChargeStatus.Open;
    public bool Posted { get; set; }
}
