using HealthFox.Domain.Enums;

namespace HealthFox.Application.Dtos;

/// <summary>A lightweight operation result carrying either a value or an error message.</summary>
public readonly record struct Result<T>(bool Success, T? Value, string? Error)
{
    public static Result<T> Ok(T value) => new(true, value, null);
    public static Result<T> Fail(string error) => new(false, default, error);
}

public record PatientDto(
    string Mrn, string LastName, string FirstName, DateOnly DateOfBirth,
    int Age, string Sex, string Phone, string Address1, string City,
    string Province, string PostalCode, string PayerCode, decimal Balance, bool Active);

public record CreatePatientRequest(
    string LastName, string FirstName, DateOnly DateOfBirth, string Sex,
    string Phone, string Address1, string City, string Province,
    string PostalCode, string PayerCode);

public record ProviderDto(
    string Npi, string LastName, string FirstName, string Specialty, bool Active);

public record ServiceCodeDto(
    string Code, string Description, decimal BaseFee, bool Taxable, string Specialty);

public record AppointmentDto(
    string ApptId, string PatientMrn, string PatientName, string ProviderNpi,
    string ProviderName, DateOnly Date, string Time, int DurationMinutes,
    string ServiceCode, AppointmentStatus Status);

public record BookAppointmentRequest(
    string PatientMrn, string ProviderNpi, DateOnly Date, string Time,
    int DurationMinutes, string ServiceCode);

public record ChargePreviewDto(
    decimal BaseFee, decimal SeniorDiscount, decimal DiscountedFee,
    decimal InsurancePaid, decimal Tax, decimal PatientResponsibility);

public record BillingChargeDto(
    string BillId, string PatientMrn, string ApptId, string ServiceCode,
    DateOnly BillDate, decimal BaseFee, decimal InsurancePaid, decimal Tax,
    decimal PatientResponsibility, ChargeStatus Status, string AgingBucket);

public record PostChargeRequest(string PatientMrn, string ApptId, string ServiceCode);

public record ApplyPaymentRequest(string PatientMrn, decimal Amount);

public record AgingRowDto(string Bucket, decimal Total);

public record ScheduleRowDto(
    string Time, string ProviderName, string PatientName, string ServiceCode, AppointmentStatus Status);
